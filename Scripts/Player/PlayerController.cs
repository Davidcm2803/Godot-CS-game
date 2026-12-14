using Godot;

/// <summary>
/// Controlador principal del jugador (núcleo) maneja el ciclo de vida de Godot,
/// las referencias a nodos, la máquina de estados central y el loop de física.
/// El resto de la lógica vive repartida en los demás archivos parciales:
///   PlayerMovement.cs -> Idle / Running / Jumping / Falling e input de movimiento
///   PlayerCombat.cs   -> Attack / AttackB / NormalAttack
///   PlayerDash.cs     -> Dash
///   PlayerParry.cs    -> Parry
///   PlayerAnimator.cs -> animación, escalas y offsets de sprite
///
/// Todos declaran "public partial class PlayerController : CharacterBody2D"
/// por lo que el compilador los une en un solo tipo: mismo nodo, mismas
/// señales, mismos campos accesibles entre archivos.
/// </summary>
public partial class PlayerController : CharacterBody2D
{
	// POCIONES curación completa (tecla F / acción "use_potion")
	[Signal] public delegate void PotionsChangedEventHandler(int current, int max);

	[ExportGroup("Potions")]
	[Export] public int MaxPotions { get; set; } = 1;

	private int _potionsLeft;
	public  int CurrentPotions => _potionsLeft;

	// True mientras el jugador está parado frente a un Checkpoint (Clic Izq. descansa en vez de atacar)
	public bool IsNearCheckpoint { get; set; } = false;

	// DANIO RECIBIDO knockback y duracion del stun al ser golpeado
	[ExportGroup("Hurt")]
	[Export] public float HurtDuration   { get; set; } = 0.28f;
	[Export] public float KnockbackForce { get; set; } = 135f;

	// ESTADOS todas las maquinas de estado del jugador viven aca
	public enum State
	{
		Idle, Running, Jumping, Falling,
		Attacking, AttackingB, NormalAttacking,
		Dashing, Parrying, Hurt, Dead
	}

	private State _state = State.Idle;
	public  State CurrentState => _state;

	private float _hurtTimer;
	private float _hitFreezeTimer;  // congela el frame tras parry exitoso

	// REFERENCIAS A NODOS todo lo que se cachea una vez en Ready
	private AnimatedSprite2D _sprite;
	private HealthSystem     _health;
	private PostureSystem    _posture;
	private Hitbox           _attackHitbox;   // onda hitbox LARGA
	private Hitbox           _attackHitboxB;  // cuerpo a cuerpo hitbox CORTA
	private Hurtbox          _hurtbox;
	private Area2D           _parryBox;
	private Marker2D         _projectileSpawn; // punto de spawn del proyectil punta de la espada

	// Espeja hitboxes / parrybox / spawn del proyectil segun _facingDir.
	// Todo se arma en el editor MIRANDO A LA DERECHA.
	private readonly FacingMirror _facingMirror = new();

	// Proyectil cargado una sola vez al inicio ajusta la ruta si cambias de carpeta
	private static readonly PackedScene ProjectileScene =
		GD.Load<PackedScene>("res://Scenes/Attacks/Projectile.tscn");

	private float Gravity => ProjectSettings.GetSetting("physics/2d/default_gravity").AsSingle();

	// GODOT LIFECYCLE

	/// <summary>Inicializa nodos y conecta senales</summary>
	public override void _Ready()
	{
		_sprite          = GetNode<AnimatedSprite2D>("AnimatedSprite");
		_health          = GetNode<HealthSystem>("HealthSystem");
		_posture         = GetNode<PostureSystem>("PostureSystem");
		_attackHitbox    = GetNode<Hitbox>("AttackHitbox");
		_attackHitboxB   = GetNode<Hitbox>("AttackHitboxB");
		_hurtbox         = GetNode<Hurtbox>("Hurtbox");
		_parryBox        = GetNode<Area2D>("ParryBox");
		_projectileSpawn = GetNodeOrNull<Marker2D>("ProjectileSpawn");


		if (_attackHitbox  == null) GD.PrintErr("[Player] AttackHitbox NO encontrado!");
		if (_attackHitboxB == null) GD.PrintErr("[Player] AttackHitboxB NO encontrado!");
		if (_hurtbox       == null) GD.PrintErr("[Player] Hurtbox NO encontrado!");
		if (_parryBox      == null) GD.PrintErr("[Player] ParryBox NO encontrado!");

		_health.Died              += OnDied;
		_health.HealthChanged     += OnHealthChangedPersist;
		_hurtbox.HitReceived      += OnHitReceived;
		_hurtbox.HitInterceptor    = InterceptHitForParry;
		_parryBox.AreaEntered     += OnParryBoxAreaEntered;
		_sprite.AnimationFinished += OnAnimationFinished;
		if (_attackHitboxB != null)
			_attackHitboxB.HitLanded += OnAttackBHitLanded;

		_parryBox.Monitoring  = false;
		_parryBox.Monitorable = false;

		_facingMirror.TrackShapesOf(_attackHitbox);
		_facingMirror.TrackShapesOf(_attackHitboxB);
		_facingMirror.TrackShapesOf(_parryBox);
		_facingMirror.Track(_projectileSpawn);
		_facingMirror.Apply(_facingDir, force: true);

		// Carga estado persistente de vida y pociones entre escenas (si existe)
		if (SceneTransition.Instance != null && SceneTransition.Instance.HasSavedPlayerState)
		{
			_potionsLeft = Mathf.Clamp(SceneTransition.Instance.SavedPotions, 0, MaxPotions);
			_health.SetCurrentHealth(SceneTransition.Instance.SavedHealth);
		}
		else
		{
			_potionsLeft = MaxPotions;
			SceneTransition.Instance?.SavePlayerState(_health.CurrentHealth, _potionsLeft);
		}
		EmitSignal(SignalName.PotionsChanged, _potionsLeft, MaxPotions);

		ApplyPendingSpawnPoint();

		ApplySpriteOffset();
	}

	// busca el punto de spawn pendiente que dejo la escena anterior y teletransporta al jugador
	private void ApplyPendingSpawnPoint()
	{
		if (SceneTransition.Instance == null) return;

		string spawnName = SceneTransition.Instance.ConsumePendingSpawnPoint();
		if (string.IsNullOrEmpty(spawnName)) return;

		// Owner = raiz del nivel donde esta instanciado el Player. Es mas
		// confiable que CurrentScene durante un cambio de escena.
		Node levelRoot = Owner ?? GetTree().CurrentScene;
		var spawn = levelRoot?.FindChild(spawnName, recursive: true, owned: false) as Node2D;
		if (spawn != null)
		{
			// El origen del Player esta en sus PIES: el Marker2D va sobre el suelo
			GlobalPosition = spawn.GlobalPosition;
			Velocity       = Vector2.Zero;
		}
		else
			GD.PrintErr($"[Player] Spawn point '{spawnName}' no encontrado en la escena.");
	}

	/// <summary>Logica principal por frame fisico</summary>
	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;
		//GD.Print($"[Player] Pos={GlobalPosition} OnFloor={IsOnFloor()} VelY={Velocity.Y}");

		// poción de curación (tecla F): se lee incluso durante hit-freeze o Hurt
		if (_state != State.Dead && Input.IsActionJustPressed("use_potion"))
			TryUsePotion();

		// congela todo durante el freeze de parry exitoso ni siquiera lee inputs
		if (_hitFreezeTimer > 0f) { _hitFreezeTimer -= dt; return; }

		// descuenta cooldowns de todas las acciones especiales cada frame
		if (_parryCdTimer > 0f) _parryCdTimer -= dt;
		if (_dashCdTimer  > 0f) _dashCdTimer  -= dt;

		// parry global (tecla Q): usable al instante en el suelo incluso cancelando ataque o encadenando parry
		bool canParry = _state != State.Dead    &&
						_state != State.Hurt    &&
						_state != State.Dashing &&
						(_state != State.Parrying || _parrySucceeded) &&
						_parryCdTimer <= 0f     &&
						IsOnFloor();
		if (canParry && Input.IsActionJustPressed("parry_"))
		{ BeginParry(); ApplySpriteOffset(); MoveAndSlide(); return; }

		// inputs de ataque se leen antes del switch para capturar clicks
		// en cualquier estado suelo o aire sin perder ninguno.
		// Tras un parry exitoso (_parrySucceeded) se puede contraatacar al instante!
		bool canAttack = _state != State.Attacking       &&
						 _state != State.AttackingB       &&
						 _state != State.NormalAttacking  &&
						 _state != State.Hurt             &&
						 _state != State.Dead             &&
						 _state != State.Dashing          &&
						 (_state != State.Parrying || _parrySucceeded);

		// en el aire cualquier ataque Attack o AttackB se convierte en
		// NormalAttack misma animacion siempre sin importar que boton se uso.
		// Si está frente a un Checkpoint, el Clic Izq. lo consume el Checkpoint para descansar.
		if (canAttack && !IsNearCheckpoint && Input.IsActionJustPressed("attack"))
		{
			if (IsOnFloor()) BeginAttack();
			else              BeginNormalAttack();
			ApplySpriteOffset();
			MoveAndSlide();
			return;
		}

		if (canAttack && Input.IsActionJustPressed("attack_b"))
		{
			if (IsOnFloor()) BeginAttackB();
			else              BeginNormalAttack();
			ApplySpriteOffset();
			MoveAndSlide();
			return;
		}

		if (canAttack && Input.IsActionJustPressed("normal_attack"))
		{ BeginNormalAttack(); ApplySpriteOffset(); MoveAndSlide(); return; }

		// dash se lee tambien de forma global igual que los ataques asi no se
		// pierde el input aunque el jugador este saltando o cayendo
		if (canAttack && _dashCdTimer <= 0f && Input.IsActionJustPressed("dash"))
		{ BeginDash(); ApplySpriteOffset(); MoveAndSlide(); return; }

		switch (_state)
		{
			case State.Idle:            StateIdle(dt);            break;
			case State.Running:         StateRunning(dt);         break;
			case State.Jumping:         StateJumping(dt);         break;
			case State.Falling:         StateFalling(dt);         break;
			case State.Attacking:       StateAttacking(dt);       break;
			case State.AttackingB:      StateAttackingB(dt);      break;
			case State.NormalAttacking: StateNormalAttacking(dt); break;
			case State.Dashing:         StateDashing(dt);         break;
			case State.Parrying:        StateParrying(dt);        break;
			case State.Hurt:            StateHurt(dt);            break;
			case State.Dead:
				// muerto: sigue cayendo y se frena, pero no lee input
				ApplyGravity(dt);
				Velocity = new Vector2(Mathf.MoveToward(Velocity.X, 0, KnockbackForce * dt * 4), Velocity.Y);
				break;
		}

		ApplySpriteOffset();
		MoveAndSlide();
	}

	/// <summary>
	/// Recibio danio aplica knockback decreciente y espera HurtDuration
	/// antes de volver a Idle o Dead
	/// </summary>
	private void StateHurt(float dt)
	{
		ApplyGravity(dt);
		Velocity    = new Vector2(Mathf.MoveToward(Velocity.X, 0, KnockbackForce * dt * 4), Velocity.Y);
		_hurtTimer += dt;

		if (_hurtTimer >= HurtDuration)
		{
			_hurtTimer = 0;
			ChangeState(_health.IsDead ? State.Dead : State.Idle);
		}
	}

	// ANIMATION FINISHED

	/// <summary>
	/// Godot llama esto cuando una animacion sin loop termina
	/// maneja fin de ataque y congelado en muerte
	/// </summary>
	private void OnAnimationFinished()
	{
		// fin de cualquier ataque el state lo procesa en el siguiente frame
		if (_state == State.Attacking      ||
			_state == State.AttackingB     ||
			_state == State.NormalAttacking)
		{
			_attackFinished = true;
			return;
		}

		// muerte congela en el ultimo frame hasta que el jugador reinicie
		if (_state == State.Dead)
		{
			_sprite.Pause();
			return;
		}
	}

	// CALLBACKS DE SENIALES

	/// <summary>
	/// El hurtbox recibio un golpe cancela hitboxes activos aplica knockback
	/// y pasa al estado Hurt
	/// </summary>
	private void OnHitReceived(float damage, Vector2 hitPos)
	{
		if (_state == State.Dead) return;
		// Breve invencibilidad post-golpe para evitar morir en 2 frames por enemigos superpuestos
		_hurtbox?.SetInvincible(0.55f);
		float dir  = GlobalPosition.X < hitPos.X ? -1 : 1;
		Velocity   = new Vector2(dir * KnockbackForce, -35);
		_hurtTimer = 0;
		_attackHitbox?.Deactivate();
		_attackHitboxB?.Deactivate();
		CancelSpecialStates();
		ChangeState(State.Hurt);
	}

	/// <summary>
	/// Limpia dash y parry si se interrumpen por un golpe o la muerte, para no
	/// dejar la mascara de colision cambiada ni el ParryBox encendido.
	/// </summary>
	private void CancelSpecialStates()
	{
		if (_state == State.Dashing)
		{
			_dashTimer = 0;
			EndDash();
		}
		if (_state == State.Parrying || _parryActive)
		{
			_parryActive    = false;
			_parrySucceeded = false;
			_parryTimer     = 0;
			_parryBox.SetDeferred(Area2D.PropertyName.Monitoring,  false);
			_parryBox.SetDeferred(Area2D.PropertyName.Monitorable, false);
		}
		if (_sprite != null)
			_sprite.SpeedScale = 1.0f;
	}

	/// <summary>La salud llego a cero desactiva hitboxes y pasa a Dead</summary>
	private void OnDied()
	{
		_attackHitbox?.Deactivate();
		_attackHitboxB?.Deactivate();
		CancelSpecialStates();
		// Died llega desde una señal de fisica: hay que usar SetDeferred
		_parryActive = false;
		_parryBox.SetDeferred(Area2D.PropertyName.Monitoring,  false);
		_parryBox.SetDeferred(Area2D.PropertyName.Monitorable, false);
		ChangeState(State.Dead);
	}

	private void OnHealthChangedPersist(float current, float max)
	{
		if (current > 0f)
			SceneTransition.Instance?.SavePlayerState(current, _potionsLeft);
	}

	// HELPERS

	/// <summary>Cambia estado limpiando flags/hitboxes del estado saliente y actualiza animacion</summary>
	private void ChangeState(State next)
	{
		// State.Dead es estrictamente terminal
		if (_state == State.Dead) return;
		if (_state == next) return;

		if (_state == State.Parrying)
		{
			_parryActive    = false;
			_parrySucceeded = false;
			_parryFollowup  = 0f;
			_parryBox?.SetDeferred(Area2D.PropertyName.Monitoring,  false);
			_parryBox?.SetDeferred(Area2D.PropertyName.Monitorable, false);
			if (_sprite != null)
				_sprite.SpeedScale = 1.0f;
		}
		else if (_state == State.Attacking || _state == State.AttackingB || _state == State.NormalAttacking)
		{
			_attackFinished = false;
			_attackHitbox?.Deactivate();
			_attackHitboxB?.Deactivate();
		}
		else if (_state == State.Dashing)
		{
			_dashTimer = 0f;
			EndDash();
		}

		_state = next;
		UpdateAnimation();
	}

	/// <summary>Aplica la gravedad del proyecto resetea Y al tocar el suelo</summary>
	private void ApplyGravity(float dt)
	{
		if (!IsOnFloor())
			Velocity = new Vector2(Velocity.X, Velocity.Y + Gravity * dt);
		else if (Velocity.Y > 0)
			Velocity = new Vector2(Velocity.X, 0);
	}

	/// <summary>Usa una poción roja para curar el 100% de la vida.</summary>
	public bool TryUsePotion()
	{
		if (_potionsLeft <= 0 || _health == null || _health.IsDead) return false;
		if (_health.CurrentHealth >= _health.MaxHealth) return false;

		_potionsLeft--;
		_health.Heal(_health.MaxHealth);
		_hurtbox?.SetInvincible(0.35f);
		SceneTransition.Instance?.SavePlayerState(_health.CurrentHealth, _potionsLeft);
		EmitSignal(SignalName.PotionsChanged, _potionsLeft, MaxPotions);

		// Destello verde-dorado de curación en el sprite
		if (_sprite != null)
		{
			_sprite.Modulate = new Color(0.65f, 1.4f, 0.75f, 1f);
			var tw = CreateTween();
			tw.TweenProperty(_sprite, "modulate", Colors.White, 0.25f);
		}
		return true;
	}

	// PROPIEDADES PUBLICAS

	public HealthSystem  Health            => _health;
	public PostureSystem Posture           => _posture;
	public bool          ParryWindowActive => _parryActive;
}
