using Godot;

/// <summary>
/// Parte parcial de PlayerController: los tres ataques del jugador.
///   Attack        (clic izquierdo) onda con proyectil, usa AttackHitbox
///   AttackB       (clic derecho)   cuerpo a cuerpo corto, usa AttackHitboxB
///   NormalAttack  (normal_attack)  ataque basico, usa AttackHitboxB, y es
///                 tambien el que se dispara siempre que se ataca en el aire
///                 (attack/attack_b se redirigen a este cuando IsOnFloor() es false)
/// </summary>
public partial class PlayerController
{
	// ATTACK onda con proyectil hitbox larga
	[ExportGroup("Combat - Attack (onda)")]
	[Export] public float AttackDuration { get; set; } = 0.35f;
	[Export] public float AttackHitStart { get; set; } = 0.08f;
	[Export] public float AttackHitEnd   { get; set; } = 0.25f;

	// ATTACKB cuerpo a cuerpo (clic derecho): jala al enemigo al lado opuesto y lo empuja (no jefes)
	[ExportGroup("Combat - AttackB (cuerpo a cuerpo / jalón)")]
	[Export] public float AttackBDuration         { get; set; } = 0.35f;
	[Export] public float AttackBHitStart         { get; set; } = 0.08f;
	[Export] public float AttackBHitEnd           { get; set; } = 0.25f;
	[Export] public float AttackBPullBehindOffset { get; set; } = 85f;
	[Export] public float AttackBPullDuration     { get; set; } = 0.16f;
	[Export] public float AttackBPushSpeed        { get; set; } = 260f;

	// NORMALATTACK ataque basico comparte hitbox corta con AttackB
	[ExportGroup("Combat - NormalAttack")]
	[Export] public float NormalAttackDuration { get; set; } = 0.35f;
	[Export] public float NormalAttackHitStart { get; set; } = 0.08f;
	[Export] public float NormalAttackHitEnd   { get; set; } = 0.25f;

	// TIMERS
	private float _attackTimer;
	private float _attackBTimer;
	private float _normalAttackTimer;
	private bool  _attackFinished = false;  // true cuando AnimationFinished dispara

	// ESTADOS

	/// <summary>
	/// Ataque onda dispara proyectil al inicio y activa AttackHitbox
	/// durante la ventana AttackHitStart a AttackHitEnd
	/// en el suelo el jugador se frena gradualmente en el aire conserva
	/// su velocidad horizontal y sigue el arco del salto
	/// </summary>
	private void StateAttacking(float dt)
	{
		ApplyGravity(dt);
		float velX = IsOnFloor()
			? Mathf.MoveToward(Velocity.X, 0, MoveSpeed * dt * 6)
			: Velocity.X;
		Velocity      = new Vector2(velX, Velocity.Y);
		_attackTimer += dt;

		if (_attackTimer >= AttackHitStart && _attackTimer < AttackHitEnd)
			_attackHitbox?.Activate();
		if (_attackTimer >= AttackHitEnd)
			_attackHitbox?.Deactivate();

		if (TryCancelAttackOnWallImpact())
		{
			_attackTimer = 0;
			return;
		}

		if (_attackFinished || _attackTimer >= AttackDuration)
		{
			_attackTimer    = 0;
			_attackFinished = false;
			_attackHitbox?.Deactivate();
			ChangeState(IsOnFloor() ? State.Idle : State.Falling);
		}
	}

	/// <summary>
	/// Ataque cuerpo a cuerpo activa AttackHitboxB corta
	/// durante la ventana AttackBHitStart a AttackBHitEnd
	/// en el suelo el jugador se frena gradualmente en el aire conserva
	/// su velocidad horizontal y sigue el arco del salto
	/// </summary>
	private void StateAttackingB(float dt)
	{
		ApplyGravity(dt);
		float velX = IsOnFloor()
			? Mathf.MoveToward(Velocity.X, 0, MoveSpeed * dt * 6)
			: Velocity.X;
		Velocity       = new Vector2(velX, Velocity.Y);
		_attackBTimer += dt;

		if (_attackBTimer >= AttackBHitStart && _attackBTimer < AttackBHitEnd)
			_attackHitboxB?.Activate();
		if (_attackBTimer >= AttackBHitEnd)
			_attackHitboxB?.Deactivate();

		if (TryCancelAttackOnWallImpact())
		{
			_attackBTimer = 0;
			return;
		}

		if (_attackFinished || _attackBTimer >= AttackBDuration)
		{
			_attackBTimer   = 0;
			_attackFinished = false;
			_attackHitboxB?.Deactivate();
			ChangeState(IsOnFloor() ? State.Idle : State.Falling);
		}
	}

	/// <summary>
	/// Ataque normal basico activa AttackHitboxB corta igual que AttackB
	/// pero con su propia animacion "NormalAttack" y timers independientes
	/// es el unico ataque que se reproduce cuando se ataca en el aire en ese
	/// caso no se frena la velocidad horizontal para que el personaje siga
	/// el arco del salto en vez de caer en seco al atacar
	/// </summary>
	private void StateNormalAttacking(float dt)
	{
		ApplyGravity(dt);
		float velX = IsOnFloor()
			? Mathf.MoveToward(Velocity.X, 0, MoveSpeed * dt * 6)
			: Velocity.X;
		Velocity             = new Vector2(velX, Velocity.Y);
		_normalAttackTimer  += dt;

		if (_normalAttackTimer >= NormalAttackHitStart && _normalAttackTimer < NormalAttackHitEnd)
			_attackHitboxB?.Activate();
		if (_normalAttackTimer >= NormalAttackHitEnd)
			_attackHitboxB?.Deactivate();

		if (TryCancelAttackOnWallImpact())
		{
			_normalAttackTimer = 0;
			return;
		}

		if (_attackFinished || _normalAttackTimer >= NormalAttackDuration)
		{
			_normalAttackTimer = 0;
			_attackFinished    = false;
			_attackHitboxB?.Deactivate();
			ChangeState(IsOnFloor() ? State.Idle : State.Falling);
		}
	}

	/// <summary>
	/// Si el jugador golpea contra una pared o estructura lateral mirando hacia ella,
	/// cancela la animación de ataque limpiamente (rebote metálico sutil).
	/// </summary>
	private bool TryCancelAttackOnWallImpact()
	{
		if (!IsOnWall()) return false;
		Vector2 wallNormal = GetWallNormal();
		// Solo cancela si está mirando hacia la pared/borde (normal opuesta a _facingDir)
		if (wallNormal.X * _facingDir >= -0.5f) return false;

		_attackFinished = false;
		_attackHitbox?.Deactivate();
		_attackHitboxB?.Deactivate();
		Velocity = new Vector2(-_facingDir * 70f, Velocity.Y);

		if (_sprite != null)
		{
			_sprite.Modulate = new Color(1.35f, 1.35f, 1.45f, 1f);
			var tw = CreateTween();
			tw.TweenProperty(_sprite, "modulate", Colors.White, 0.12f);
		}

		ChangeState(IsOnFloor() ? State.Idle : State.Falling);
		return true;
	}

	/// <summary>
	/// Cuando el ataque de Clic Derecho (AttackB) conecta con un enemigo común,
	/// lo jala hacia el lado opuesto de donde mira el jugador y lo empuja.
	/// No aplica para jefes ni para NormalAttack (E / aire).
	/// </summary>
	private void OnAttackBHitLanded(Hurtbox target)
	{
		if (_state != State.AttackingB) return;
		if (target?.GetParent() is not EnemyAI enemy) return;
		if (!enemy.CanBePulled || enemy.CurrentState == EnemyAI.State.Dead) return;

		enemy.PullAndTossBehind(
			GlobalPosition,
			_facingDir,
			AttackBPullBehindOffset,
			AttackBPushSpeed,
			AttackBPullDuration
		);
	}

	// INICIO DE ACCIONES

	/// <summary>
	/// Ataque onda calcula duracion desde animacion "Attack" ajusta ventana
	/// del hitbox a los ultimos 2 frames y dispara un proyectil desde el spawn
	/// solo se llama estando en el suelo en el aire se usa BeginNormalAttack
	/// </summary>
	private void BeginAttack()
	{
		_attackTimer    = 0;
		_attackFinished = false;

		var frames     = _sprite.SpriteFrames;
		int frameCount = frames.GetFrameCount("Attack");
		float fps      = (float)frames.GetAnimationSpeed("Attack");
		AttackDuration = fps > 0f ? frameCount / fps : 0.60f;

		// hitbox activo en los ultimos 2 frames ajusta el "2f" si queres mas o menos
		float frameDuration = fps > 0f ? 1f / fps : 0.08f;
		AttackHitStart = AttackDuration - (frameDuration * 2f);
		AttackHitEnd   = AttackDuration - (frameDuration * 0.5f);

		// dispara proyectil desde el Marker2D o desde offset fijo como fallback.
		// IMPORTANTE: AddChild ANTES de asignar GlobalPosition, si no cuando la
		// escena padre tiene position != (0,0) (ej. level2) se desplaza mal.
		if (ProjectileScene != null)
		{
			var projectile       = ProjectileScene.Instantiate<Projectile>();
			projectile.Direction = _facingDir;
			GetParent().AddChild(projectile);
			projectile.GlobalPosition = _projectileSpawn != null
				? _projectileSpawn.GlobalPosition
				: GlobalPosition + new Vector2(_facingDir * 45f, -45f);
		}

		ChangeState(State.Attacking);
	}

	/// <summary>
	/// Ataque cuerpo a cuerpo calcula duracion desde animacion "AttackB"
	/// solo se llama estando en el suelo en el aire se usa BeginNormalAttack
	/// </summary>
	private void BeginAttackB()
	{
		_attackBTimer   = 0;
		_attackFinished = false;
		var frames      = _sprite.SpriteFrames;
		int frameCount  = frames.GetFrameCount("AttackB");
		float fps       = (float)frames.GetAnimationSpeed("AttackB");
		AttackBDuration = fps > 0f ? frameCount / fps : 0.35f;

		float frameDuration = fps > 0f ? 1f / fps : 0.08f;
		AttackBHitStart = AttackBDuration * 0.35f;
		AttackBHitEnd   = AttackBDuration - (frameDuration * 1.5f);

		ChangeState(State.AttackingB);
	}

	/// <summary>
	/// Ataque normal basico calcula duracion desde animacion "NormalAttack"
	/// comparte AttackHitboxB con AttackB pero tiene su propia animacion y timers
	/// es tambien el ataque que se usa siempre que se ataca en el aire
	/// </summary>
	private void BeginNormalAttack()
	{
		_normalAttackTimer = 0;
		_attackFinished    = false;
		var frames         = _sprite.SpriteFrames;
		int frameCount     = frames.GetFrameCount("NormalAttack");
		float fps          = (float)frames.GetAnimationSpeed("NormalAttack");
		NormalAttackDuration = fps > 0f ? frameCount / fps : 0.35f;

		// hitbox activo en los ultimos 2 frames igual que los otros ataques
		float frameDuration  = fps > 0f ? 1f / fps : 0.08f;
		NormalAttackHitStart = NormalAttackDuration - (frameDuration * 2f);
		NormalAttackHitEnd   = NormalAttackDuration - (frameDuration * 0.5f);

		ChangeState(State.NormalAttacking);
	}
}
