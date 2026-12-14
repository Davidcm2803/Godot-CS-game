using Godot;

/// <summary>
/// Parte parcial de EnemyAI: locomoción básica. Patrulla automáticamente
/// desde su posición inicial usando PatrolRange, espera en cada extremo,
/// y persigue al jugador (Chase) cuando lo tiene a la vista.
///
/// Métodos "protected virtual" para que las subclases puedan cambiar SOLO
/// lo que necesitan sin reescribir todo el enemigo:
///   - EnemyFlying  sobreescribe ApplyGravity (no cae) y StateChase (persigue también en Y)
///   - EnemyRanged  sddobreescribe StateChase (mantiene distancia en vez de cerrarla)
/// </summary>
public partial class EnemyAI
{
	[ExportGroup("Movement")]
	[Export] public float PatrolSpeed  { get; set; } = 60f;
	[Export] public float ChaseSpeed   { get; set; } = 140f;
	[Export] public float Gravity      { get; set; } = 900f;
	[Export] public float MaxFallSpeed { get; set; } = 600f;

	[ExportGroup("Patrol")]
	// Tiempo de espera al llegar a un extremo de la patrulla
	[Export] public float IdleWaitTime { get; set; } = 1.5f;
	// Distancia en píxeles que patrulla hacia cada lado desde su posición inicial
	[Export] public float PatrolRange  { get; set; } = 150f;
	// Segundos que espera antes de empezar a patrullar — evita que salga corriendo al arrancar
	[Export] public float StartDelay   { get; set; } = 0.3f;

	// protected: las subclases pueden necesitar leer/ajustar el estado de
	// patrulla y persecución (ej. EnemyBoss podría querer resetear _idleTimer).
	protected float _idleTimer       = 0f;
	protected float _startDelayTimer = 0f;   // cuenta regresiva del delay inicial
	protected bool  _startReady      = false; // true recién cuando el delay inicial terminó

	protected int   _facingDir     = -1;
	protected int   _patrolDir     =  1;
	protected float _patrolOriginX =  0f;

	// Guarda la posición real del nodo como centro de patrulla — se llama
	// diferido desde _Ready (ver EnemyAI.cs) para asegurar que GlobalPosition
	// ya tiene el valor final puesto en el editor/escena.
	//
	// BUGFIX: antes esto ponía "_startReady = true" acá mismo, lo que anulaba
	// StartDelay por completo (este método corre casi en el mismo frame que
	// _Ready gracias a CallDeferred). Ahora _startReady lo maneja únicamente
	// el conteo de _startDelayTimer en _PhysicsProcess (ver EnemyAI.cs), así
	// el delay inicial funciona de verdad.
	private void InitPatrolOrigin()
	{
		_patrolOriginX = GlobalPosition.X;
		UpdateAnimation();   // fuerza la animación acorde al estado actual, sin pasar por el guard de ChangeState
	}

	// Mueve al enemigo de un extremo al otro dentro del rango de patrulla
	protected virtual void StatePatrol(float dt)
	{
		// Si detecta al jugador, abandona la patrulla inmediatamente
		if (_playerInSight) { ChangeState(State.Chase); return; }

		float leftLimit  = _patrolOriginX - PatrolRange;
		float rightLimit = _patrolOriginX + PatrolRange;
		float targetX    = _patrolDir > 0 ? rightLimit : leftLimit;
		float distX      = targetX - GlobalPosition.X;

		if (Mathf.Abs(distX) < 8f)
		{
			// Llegó al extremo — espera antes de dar la vuelta
			Velocity   = new Vector2(0f, Velocity.Y);
			_idleTimer = IdleWaitTime;
			ChangeState(State.Idle);
		}
		else
		{
			_facingDir = distX > 0 ? 1 : -1;
			Velocity   = new Vector2(_facingDir * PatrolSpeed, Velocity.Y);
			UpdateSpriteFacing();
		}
	}

	// Pausa en el extremo de la patrulla antes de invertir dirección
	protected virtual void StateIdle(float dt)
	{
		Velocity    = new Vector2(0f, Velocity.Y);
		_idleTimer -= dt;

		// Si ve al jugador durante la pausa, lo persigue de inmediato
		if (_playerInSight) { ChangeState(State.Chase); return; }

		if (_idleTimer <= 0f)
		{
			_patrolDir = -_patrolDir;
			ChangeState(State.Patrol);
		}
	}

	// Persigue al jugador — si ya está en rango, se frena y ataca.
	//
	// BUGFIX: acá se restaba _attackCdTimer una segunda vez (el core ya lo
	// hace una vez por frame antes del switch, en EnemyAI.cs). Restarlo acá
	// también hacía que el cooldown de ataque corriera al doble de velocidad
	// mientras el enemigo perseguía. Se quitó ese bloque.
	protected virtual void StateChase(float dt)
	{
		// Perdió de vista al jugador — vuelve a patrullar
		if (_player == null || !_playerInSight) { ChangeState(State.Patrol); return; }

		// En rango de ataque — se frena, se orienta y ataca
		if (_playerInRange)
		{
			Velocity = new Vector2(0f, Velocity.Y);
			float dirX = _player.GlobalPosition.X - GlobalPosition.X;
			_facingDir = dirX > 0 ? 1 : -1;
			UpdateSpriteFacing();

			// Ataca apenas el cooldown lo permite
			if (_attackCdTimer <= 0f)
				ChangeState(State.PreAttack);

			return;
		}

		// Fuera de rango — corre hacia el jugador a velocidad completa desde el primer frame.
		// Zona muerta horizontal: si el jugador está justo encima (ej. en una plataforma),
		// se detiene en vez de girar izq/der 60 veces por segundo ("efecto espejo").
		float chaseDir = _player.GlobalPosition.X - GlobalPosition.X;
		if (Mathf.Abs(chaseDir) < 16f)
		{
			Velocity = new Vector2(0f, Velocity.Y);
			return;
		}
		_facingDir = chaseDir > 0 ? 1 : -1;

		// Bonus de velocidad cuanto más cerca está — cierre de distancia explosivo,
		// no una persecución pareja tipo "trote".
		float distance   = Mathf.Abs(chaseDir);
		float closeBoost = Mathf.Clamp(1f - (distance / AggroRange), 0f, 1f); // 0 lejos -> 1 cerca
		float speed      = ChaseSpeed * (1f + closeBoost * 0.5f); // hasta +50% al estar cerca

		Velocity = new Vector2(_facingDir * speed, Velocity.Y);
		UpdateSpriteFacing();
	}

	// Gravedad estándar, con velocidad de caída limitada. EnemyFlying la
	// sobreescribe vacía para no caer nunca.
	protected virtual void ApplyGravity(float dt)
	{
		if (!IsOnFloor())
		{
			float newVY = Velocity.Y + Gravity * dt;
			Velocity = new Vector2(Velocity.X, Mathf.Min(newVY, MaxFallSpeed));
		}
		else if (Velocity.Y > 0f)
		{
			Velocity = new Vector2(Velocity.X, 0f);
		}
	}
}
