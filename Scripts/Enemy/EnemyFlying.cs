using Godot;

/// <summary>
/// EnemyFlying.cs
/// Subclase POO de EnemyAI para enemigos voladores (Murciélagos y ArchDemon).
/// - Vuelo libre en 2D (arriba, abajo, izquierda, derecha y diagonales) con
///   dirección suave (steering) sin gravedad.
/// - Patrulla aérea 2D eligiendo puntos aleatorios en un área elíptica.
/// - Persecución en picada diagonal y reposicionamiento en altura durante cooldown.
/// - Esquiva aérea (State.Evade): evade en diagonal hacia atrás/arriba cuando el
///   jugador ataca cerca o justo tras completar un ataque.
/// </summary>
public partial class EnemyFlying : EnemyAI
{
	[ExportGroup("Flying (Vuelo libre 2D)")]
	[Export] public float PatrolRadiusX  { get; set; } = 160f;
	[Export] public float PatrolRadiusY  { get; set; } = 95f;
	[Export] public float MinHeightAbove { get; set; } = 150f; // cuánto puede subir sobre su spawn
	[Export] public float MaxHeightBelow { get; set; } = 170f; // cuánto puede bajar bajo su spawn
	[Export] public float Acceleration   { get; set; } = 520f;
	[Export] public float HoverAmplitude { get; set; } = 24f;
	[Export] public float HoverSpeed     { get; set; } = 3.6f;

	[ExportGroup("Evade (Esquiva aérea)")]
	[Export] public bool  CanEvade             { get; set; } = true;
	[Export] public float EvadeSpeed           { get; set; } = 340f;
	[Export] public float EvadeDuration        { get; set; } = 0.28f;
	[Export] public float EvadeCooldown        { get; set; } = 2.0f;
	[Export] public float EvadeTriggerDistance { get; set; } = 140f;

	protected Vector2 _spawnPos;
	protected Vector2 _patrolTarget;
	protected Vector2 _evadeVelocity;
	protected float   _hoverTime    = 0f;
	protected float   _evadeTimer   = 0f;
	protected float   _evadeCdTimer = 0f;
	protected float   _chaseSide    = -1f; // histéresis de lado para no cruzar/voltear al pasar debajo

	private static readonly RandomNumberGenerator _rng = new();

	public override void _Ready()
	{
		base._Ready();
		_rng.Randomize();
		CallDeferred(MethodName.InitFlightOrigin);
	}

	private void InitFlightOrigin()
	{
		_spawnPos = GlobalPosition;
		PickNextPatrolPoint();
	}

	private void PickNextPatrolPoint()
	{
		float rx = PatrolRadiusX > 0f ? PatrolRadiusX : PatrolRange;
		float ox = _rng.RandfRange(-rx, rx);
		float oy = _rng.RandfRange(-PatrolRadiusY, PatrolRadiusY);
		_patrolTarget = ClampFlightPosition(_spawnPos + new Vector2(ox, oy));
	}

	protected Vector2 ClampFlightPosition(Vector2 pos)
	{
		float minY = _spawnPos.Y - MinHeightAbove;
		float maxY = _spawnPos.Y + MaxHeightBelow;
		return new Vector2(pos.X, Mathf.Clamp(pos.Y, minY, maxY));
	}

	protected override bool IsMovingForAnimation() => Velocity.Length() > 10f;

	protected override void ApplyGravity(float dt)
	{
		// Los voladores se mueven libremente en 2D sin gravedad.
		if (_evadeCdTimer > 0f)
			_evadeCdTimer -= dt;
	}

	// Detección 2D completa (los voladores atacan también desde arriba/diagonal)
	protected override void UpdateDetection()
	{
		base.UpdateDetection();
		if (_player == null) return;

		Vector2 targetCenter = _player.GlobalPosition + new Vector2(0f, -40f);
		float dist2D = GlobalPosition.DistanceTo(targetCenter);
		_playerInRange = dist2D <= AttackRange;

		// Si el jugador inicia un ataque muy cerca, el volador puede evadir en diagonal
		if (CanEvade && _evadeCdTimer <= 0f &&
			(_state == State.Chase || _state == State.PreAttack) &&
			dist2D <= EvadeTriggerDistance &&
			_player is PlayerController pc &&
			(pc.CurrentState == PlayerController.State.Attacking ||
			 pc.CurrentState == PlayerController.State.AttackingB ||
			 pc.CurrentState == PlayerController.State.NormalAttacking))
		{
			BeginEvade();
		}
	}

	// Patrulla libre 2D (arriba, abajo, diagonales, izquierda y derecha)
	protected override void StatePatrol(float dt)
	{
		if (_playerInSight) { ChangeState(State.Chase); return; }

		_hoverTime += dt;
		Vector2 toTarget = _patrolTarget - GlobalPosition;

		if (toTarget.Length() < 18f)
		{
			_idleTimer = IdleWaitTime * 0.6f;
			ChangeState(State.Idle);
			return;
		}

		Vector2 dir = toTarget.Normalized();
		Vector2 desired = dir * PatrolSpeed + new Vector2(0f, Mathf.Sin(_hoverTime * HoverSpeed) * HoverAmplitude);
		Velocity = Velocity.MoveToward(desired, Acceleration * dt);

		if (Mathf.Abs(dir.X) > 0.2f)
			SetFacingToward(_patrolTarget.X, deadzone: 28f);
	}

	protected override void StateIdle(float dt)
	{
		if (_playerInSight) { ChangeState(State.Chase); return; }

		_hoverTime += dt;
		_idleTimer -= dt;
		Vector2 hoverVel = new Vector2(0f, Mathf.Sin(_hoverTime * HoverSpeed) * HoverAmplitude);
		Velocity = Velocity.MoveToward(hoverVel, Acceleration * dt);

		if (_idleTimer <= 0f)
		{
			PickNextPatrolPoint();
			ChangeState(State.Patrol);
		}
	}

	// Persecución 2D diagonal: en picada para atacar, y vuela en altura mientras espera cooldown
	protected override void StateChase(float dt)
	{
		if (_player == null || !_playerInSight)
		{
			ChangeState(State.Patrol);
			return;
		}

		_hoverTime += dt;
		Vector2 playerCenter = _player.GlobalPosition + new Vector2(0f, -40f);
		float dx = playerCenter.X - GlobalPosition.X;

		// Histéresis lateral: solo cambia de lado si el jugador se alejó >= 55px al otro costado
		if (dx > 55f) _chaseSide = -1f;
		else if (dx < -55f) _chaseSide = 1f;

		SetFacingToward(playerCenter.X, deadzone: 52f);

		if (_playerInRange && _attackCdTimer <= 0f)
		{
			Velocity = Velocity.MoveToward(Vector2.Zero, Acceleration * dt);
			ChangeState(State.PreAttack);
			return;
		}

		// Si está en cooldown, mantiene altura diagonal sobre el jugador;
		// si va a atacar, busca un punto de golpeo lateral limpio sin meterse encima de tu cara.
		Vector2 desiredPos;
		if (_attackCdTimer > 0f)
		{
			desiredPos = ClampFlightPosition(playerCenter + new Vector2(_chaseSide * 125f, -95f));
		}
		else
		{
			float strikeStandOff = Mathf.Clamp(AttackRange * 0.68f, 54f, 108f);
			desiredPos = ClampFlightPosition(playerCenter + new Vector2(_chaseSide * strikeStandOff, -14f));
		}

		Vector2 toGoal = desiredPos - GlobalPosition;
		Vector2 dir = toGoal.LengthSquared() > 4f ? toGoal.Normalized() : Vector2.Zero;
		Vector2 desiredVel = dir * ChaseSpeed + new Vector2(0f, Mathf.Sin(_hoverTime * HoverSpeed) * HoverAmplitude);
		Velocity = Velocity.MoveToward(desiredVel, Acceleration * dt);
	}

	protected override void StateAttack(float dt)
	{
		// Pequeña picada hacia el jugador durante el ataque
		Velocity = Velocity.MoveToward(Vector2.Zero, Acceleration * 0.7f * dt);
		_attackTimer += dt;
		UpdateAttackHitboxWindow();

		if (_attackFinished || _attackTimer >= AttackDuration)
		{
			_attackTimer    = 0f;
			_attackFinished = false;
			_attackCdTimer  = AttackCooldown;
			_attackHitbox?.Deactivate();

			// Tras atacar, si puede evadir, retrocede en diagonal hacia arriba (hit-and-run)
			if (CanEvade && _evadeCdTimer <= 0f)
				BeginEvade();
			else
				ChangeState(_playerInSight ? State.Chase : State.Patrol);
		}
	}

	protected override void StateEvade(float dt)
	{
		_evadeTimer -= dt;
		Velocity = Velocity.MoveToward(_evadeVelocity, Acceleration * 2.5f * dt);

		// Respeta techo/suelo de vuelo para no salir de la pantalla
		GlobalPosition = ClampFlightPosition(GlobalPosition);

		if (_evadeTimer <= 0f)
		{
			if (_sprite != null) _sprite.Modulate = BaseSpriteTint;
			ChangeState(_playerInSight ? State.Chase : State.Patrol);
		}
	}

	protected override void OnExitState(State prev)
	{
		base.OnExitState(prev);
		if (prev == State.Evade && _sprite != null)
			_sprite.Modulate = BaseSpriteTint;
	}

	protected override void OnHitReceived(float damage, Vector2 hitPos)
	{
		base.OnHitReceived(damage, hitPos);
		// Tras recibir un golpe, si no murió ni está stunneado y tiene esquiva, se reposiciona pronto
		if (_state == State.Hurt && CanEvade && _evadeCdTimer <= 0f)
			_evadeCdTimer = 0.45f;
	}

	protected void BeginEvade()
	{
		_attackHitbox?.Deactivate();
		_evadeTimer   = EvadeDuration;
		_evadeCdTimer = EvadeCooldown;

		float awayX = (_player != null && _player.GlobalPosition.X > GlobalPosition.X) ? -1f : 1f;
		// Esquiva diagonal hacia atrás y arriba (o abajo si ya está muy arriba)
		float vertY = (GlobalPosition.Y <= _spawnPos.Y - MinHeightAbove * 0.65f) ? 0.55f : -0.65f;
		_evadeVelocity = new Vector2(awayX * 0.85f, vertY).Normalized() * EvadeSpeed;

		// Breves i-frames y destello violeta-celeste durante la esquiva aérea
		_hurtbox?.SetInvincible(EvadeDuration);
		if (_sprite != null)
			_sprite.Modulate = new Color(0.75f, 0.95f, 1.45f, 0.88f);

		// Cambia primero a State.Evade ("Running" 128px) y LUEGO aplica el flip,
		// evitando voltear 1 frame el sprite ancho de "Attack" (256px).
		ChangeState(State.Evade);
		_facingDir = -((int)awayX);
		UpdateSpriteFacing("Running");
	}
}
