using Godot;

/// <summary>
/// IA del enemigo (núcleo). Maneja el ciclo de vida de Godot, las referencias
/// a nodos, la máquina de estados central, el loop de física y la barra de
/// vida flotante. El resto de la lógica vive repartida en los demás
/// archivos parciales:
///   EnemyMovement.cs  -> Patrol / Idle / Chase, gravedad
///   EnemyCombat.cs    -> PreAttack / Attack / Hurt / Stunned, daño y muerte
///   EnemyDetection.cs -> detección del jugador por distancia (Aggro/Deaggro/Attack range)
///   EnemyAnimator.cs  -> animación, escala y orientación del sprite
///
/// Todos declaran "public partial class EnemyAI : CharacterBody2D" por lo
/// que el compilador los une en un solo tipo: mismo nodo, mismas señales,
/// mismos campos accesibles entre archivos.
///
/// HERENCIA: los campos que las subclases (EnemyFlying, EnemyRanged,
/// EnemyBoss) puedan necesitar están marcados "protected" en vez de
/// "private", y los métodos de comportamiento son "protected virtual" para
/// poder hacer override sin reescribir todo el enemigo.
/// </summary>
public partial class EnemyAI : CharacterBody2D
{
	[ExportGroup("Datos del enemigo")]
	// Recurso .tres con todos los valores balanceables (vida, velocidad,
	// rangos, daño, tamaño en pantalla). Asigná uno distinto por tipo de
	// enemigo (normal, volador, mago, jefe) sin tocar código.
	[Export] public EnemyStats Stats { get; set; }

	[ExportGroup("Debug")]
	// Activa los GD.Print de diagnóstico repartidos en los archivos parciales.
	// Dejalo en false para no ensuciar la consola en partidas normales.
	[Export] public bool DebugLogs { get; set; } = false;

	// Posición vertical de la barra de vida sobre la cabeza del enemigo (origen en pies)
	[Export] public float HealthBarOffsetY { get; set; } = -105f;

	public enum State { Patrol, Idle, Chase, PreAttack, Attack, Evade, Hurt, Stunned, Dead }

	protected State _state = State.Patrol;
	public State CurrentState => _state;

	// Seguridad de muerte: evita dobles tweens y garantiza QueueFree aunque falle AnimationFinished
	protected bool  _deathFadeStarted    = false;
	protected float _deathFailsafeTimer  = 0f;

	// Solo los enemigos comunes pueden ser jalados/cambiados de lado con AttackB (no los jefes)
	public virtual bool CanBePulled => true;

	// --- Referencias a nodos hijos (protected: las subclases pueden necesitarlas) ---
	protected AnimatedSprite2D _sprite;
	protected HealthSystem     _health;
	protected PostureSystem    _posture;
	protected Hitbox           _attackHitbox;
	protected Hurtbox          _hurtbox;
	protected CollisionShape2D _bodyCollision;
	protected ProgressBar      _healthBar;

	protected Vector2 _baseSpriteScale;
	protected readonly FacingMirror _facingMirror = new();

	protected System.Collections.Generic.Dictionary<string, float> _animScaleFactor = new();
	protected const string ReferenceAnimation = "Idle";

	public override void _Ready()
	{
		// Persistencia estilo Souls: si este enemigo/boss ya murió y aún no se descansó
		// en un checkpoint, permanece muerto al volver a entrar a la escena.
		if (SceneTransition.Instance != null && SceneTransition.Instance.IsEnemyDefeated(GetPersistentId()))
		{
			QueueFree();
			return;
		}

		_sprite       = GetNode<AnimatedSprite2D>("AnimatedSprite");
		_health       = GetNode<HealthSystem>("HealthSystem");
		_posture      = GetNode<PostureSystem>("PostureSystem");
		_attackHitbox  = GetNodeOrNull<Hitbox>("AttackHitbox");
		_hurtbox       = GetNodeOrNull<Hurtbox>("Hurtbox");
		_bodyCollision = GetNodeOrNull<CollisionShape2D>("CollisionShape2D");

		_facingMirror.TrackShapesOf(_attackHitbox);
		_facingMirror.TrackShapesOf(_hurtbox);

		// Aplica los valores del recurso EnemyStats a los campos exportados
		// que viven en los otros archivos parciales (PatrolSpeed, ChaseSpeed,
		// AggroRange, etc). Es parte de la misma clase gracias a "partial".
		ApplyStats();

		if (DebugLogs)
			GD.Print($"[EnemyAI] _Ready — MaxHealth={_health?.MaxHealth}");

		// Calcula la duración real del ataque desde la animación, así no hay
		// que ir a mano cada vez que cambia el sprite sheet.
		var frames     = _sprite.SpriteFrames;
		int frameCount = frames.GetFrameCount("Attack");
		float fps      = (float)frames.GetAnimationSpeed("Attack");
		AttackDuration = (fps > 0f) ? (frameCount / fps) : 0.60f;

		_sprite.AnimationFinished += OnAnimationFinished;
		_sprite.FrameChanged      += OnSpriteFrameChanged;

		// Busca la referencia al jugador por grupo, para la detección por distancia.
		InitPlayerReference();

		// IMPORTANTE: guarda el origen DESPUÉS de que el nodo esté colocado en
		// la escena. CallDeferred garantiza que GlobalPosition ya tiene el
		// valor final del editor.
		CallDeferred(MethodName.InitPatrolOrigin);

		// Conecta señales
		_health.Died          += OnDied;
		_health.HealthChanged += OnHealthChanged;
		if (_hurtbox != null)
			_hurtbox.HitReceived += OnHitReceived;
		_posture.PostureBroken   += OnPostureBroken;
		_posture.PostureRestored += OnPostureRestored;

		// Barra de vida flotante
		_healthBar = new ProgressBar();
		_healthBar.MaxValue          = _health.MaxHealth;
		_healthBar.Value             = _health.MaxHealth;
		_healthBar.ShowPercentage    = false;
		_healthBar.CustomMinimumSize = new Vector2(60, 8);

		var redFill = new StyleBoxFlat();
		redFill.BgColor = new Color(0.85f, 0.1f, 0.1f);
		_healthBar.AddThemeStyleboxOverride("fill", redFill);

		var redBg = new StyleBoxFlat();
		redBg.BgColor = new Color(0.2f, 0.0f, 0.0f);
		_healthBar.AddThemeStyleboxOverride("background", redBg);

		AddChild(_healthBar);

		// Empieza quieto — el delay evita que salga corriendo al primer frame
		_startDelayTimer = StartDelay;
		_startReady       = false;
		_sprite.Play("Idle");

		// El tamaño en pantalla se calcula DESPUÉS de aplicar Stats, porque
		// depende de Stats.TargetHeightPixels.
		ComputeAnimationScales();

		// Aplica el flip inicial de sprite y zonas según _facingDir de arranque
		_facingMirror.Apply(_facingDir, force: true);
		UpdateSpriteFacing();
	}

	// Copia los valores del recurso EnemyStats a los campos de esta instancia.
	// Si no se asignó ningún Stats en el editor, se quedan los defaults
	// exportados en cada archivo parcial (útil mientras se prueba sin recurso,
	// pero avisa por consola para que no se te pase sin querer).
	protected virtual void ApplyStats()
	{
		if (Stats == null)
		{
			GD.PrintErr($"[EnemyAI] '{Name}' no tiene un EnemyStats asignado — usando valores por defecto del editor.");
			return;
		}

		_health.MaxHealth = Stats.MaxHealth;
		_health.ResetHealth();

		PatrolSpeed  = Stats.PatrolSpeed;
		ChaseSpeed   = Stats.ChaseSpeed;

		AggroRange   = Stats.AggroRange;
		DeaggroRange = Stats.DeaggroRange;
		AttackRange  = Stats.AttackRange;

		AttackDamage   = Stats.AttackDamage;
		AttackCooldown = Stats.AttackCooldown;
		KnockbackForce = Stats.KnockbackForce;

		if (_attackHitbox != null)
			_attackHitbox.Damage = AttackDamage;
	}

	// Mantiene la barra de vida centrada sobre el enemigo cada frame
	public override void _Process(double delta)
	{
		if (_healthBar != null)
			_healthBar.Position = new Vector2(-_healthBar.Size.X / 2f, HealthBarOffsetY);
	}

	private void OnSpriteFrameChanged()
	{
		// Mantiene los frames de Death anclados sobre el piso (sin hundirse)
		if (_state == State.Dead)
		{
			UpdateSpriteFacing("Death");
			return;
		}

		// Sincroniza el hitbox de ataque al milisegundo exacto del cambio de frame
		if (_state == State.Attack)
			UpdateAttackHitboxWindow();
	}

	protected void StartDeathFadeAndFree()
	{
		if (_deathFadeStarted) return;
		_deathFadeStarted = true;
		float fadeTime = this is EnemyBoss ? 0.65f : 0.25f;
		var tw = CreateTween();
		tw.TweenProperty(this, "modulate:a", 0f, fadeTime);
		tw.TweenCallback(Callable.From(QueueFree));
	}

	// Se dispara cuando la animación sin loop termina
	private void OnAnimationFinished()
	{
		if (_state == State.Attack)
			_attackFinished = true;

		// Al terminar la animación de muerte, desvanece y elimina el nodo para
		// que no queden píxeles sueltos ni colisiones residuales en el nivel.
		if (_state == State.Dead)
			StartDeathFadeAndFree();
	}

	// Actualiza la barra de vida cuando el enemigo recibe daño
	private void OnHealthChanged(float current, float max)
	{
		if (DebugLogs)
			GD.Print($"[EnemyAI] HealthChanged: {current}/{max}");

		if (_healthBar != null)
		{
			_healthBar.MaxValue = max;
			_healthBar.Value    = current;
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		// Muerto — no hace nada, sin física, sin movimiento (con failsafe para garantizar eliminación)
		if (_state == State.Dead)
		{
			if (!_deathFadeStarted)
			{
				_deathFailsafeTimer -= (float)delta;
				if (_deathFailsafeTimer <= 0f)
					StartDeathFadeAndFree();
			}
			return;
		}

		float dt = (float)delta;

		// Delay inicial: el enemigo espera quieto antes de empezar a patrullar.
		// BUGFIX: antes este timer bajaba pero nunca ponía _startReady en true,
		// así que el enemigo se quedaba congelado para siempre. Ahora sí se
		// habilita cuando el timer llega a cero.
		if (!_startReady)
		{
			_startDelayTimer -= dt;
			if (_startDelayTimer <= 0f)
				_startReady = true;

			ApplyGravity(dt);
			MoveAndSlide();
			return;
		}

		if (_attackCdTimer > 0f) _attackCdTimer -= dt;
		if (_facingFlipCd  > 0f) _facingFlipCd  -= dt;

		// Actualiza _playerInSight / _playerInRange según distancia real al jugador
		UpdateDetection();

		switch (_state)
		{
			case State.Patrol:    StatePatrol(dt);    break;
			case State.Idle:      StateIdle(dt);      break;
			case State.Chase:     StateChase(dt);     break;
			case State.PreAttack: StatePreAttack(dt); break;
			case State.Attack:    StateAttack(dt);    break;
			case State.Evade:     StateEvade(dt);     break;
			case State.Hurt:      StateHurt(dt);      break;
			case State.Stunned:   StateStunned(dt);   break;
		}

		ApplyGravity(dt);
		ApplyBodySpacingAndContactDamage(dt);
		MoveAndSlide();

		// Si está en Patrol/Chase pero quieto (ej. esperando cooldown de ataque),
		// cambia automáticamente entre Idle y Running para no caminar en el sitio.
		if (_state == State.Chase || _state == State.Patrol)
			UpdateAnimation();
	}

	// Cambia el estado con limpieza determinística al salir y entrar (evita timers residuales
	// como _attackTimer sucio que cortaban/reiniciaban el siguiente ataque del Boss o enemigos).
	protected void ChangeState(State next)
	{
		// State.Dead es estrictamente terminal: ningún evento puede revivir a un enemigo muerto.
		if (_state == State.Dead) return;
		if (_state == next) return;

		State prev = _state;
		if (DebugLogs)
			GD.Print($"[EnemyAI] Estado: {prev} -> {next}");

		OnExitState(prev);
		_state = next;
		OnEnterState(next);
		UpdateAnimation();

		// Garantiza que las animaciones one-shot siempre arranquen en el frame 0 exacto
		if (next == State.Attack)
			RestartAnimationFromZero("Attack");
		else if (next == State.Hurt || next == State.Stunned)
			RestartAnimationFromZero("Hurt");
		else if (next == State.Dead)
			RestartAnimationFromZero("Death");
	}

	protected virtual void OnExitState(State prev)
	{
		switch (prev)
		{
			case State.Attack:
				_attackHitbox?.Deactivate();
				_attackTimer    = 0f;
				_attackFinished = false;
				break;
			case State.PreAttack:
				_preAttackTimer = 0f;
				break;
			case State.Stunned:
				if (_sprite != null) _sprite.Modulate = BaseSpriteTint;
				break;
		}
	}

	protected virtual void OnEnterState(State next)
	{
		switch (next)
		{
			case State.Attack:
				_attackTimer    = 0f;
				_attackFinished = false;
				_attackHitbox?.Deactivate();
				break;
			case State.PreAttack:
				_preAttackTimer = 0f;
				break;
		}
	}

	// Hook virtual para subclases con esquiva activa (ej. EnemyFlying)
	protected virtual void StateEvade(float dt)
	{
		ChangeState(_playerInSight ? State.Chase : State.Patrol);
	}

	// Hook virtual para que subclases con movimiento 2D (voladores) evalúen velocidad en X e Y
	protected virtual bool IsMovingForAnimation() => Mathf.Abs(Velocity.X) > 5f;

	// Tinte base del sprite (override en EnemyBoss fase 2, etc.)
	protected virtual Color BaseSpriteTint => Colors.White;

	public HealthSystem  Health  => _health;
	public PostureSystem Posture => _posture;

	protected string GetPersistentId()
	{
		string scenePath = SceneTransition.GetLevelScenePath(this);
		return $"{scenePath}::{Name}";
	}
}
