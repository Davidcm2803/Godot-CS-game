using Godot;

/// <summary>
/// EnemyArchDemon.cs
/// Subclase POO de EnemyFlying (mini-jefe / élite aéreo de alta dificultad).
/// - Apunta y rota su ataque en 360° hacia el jugador (horizontal, diagonal hacia abajo
///   desde el aire o hacia arriba en plataformas).
/// - Lanza proyectiles de energía oscura rotatorios (EnemyDarkBolt.tscn) sincronizados
///   con los frames exactos de descarga (f7 y ráfaga predictiva en f10).
/// - Rota también su AttackHitbox cercano en dirección al jugador para castigar cercanía
///   (parreable con Q en frames 7..11 para derribarlo/paralizarlo).
/// - Hiper-armadura durante el conjuro, esquiva aérea reactiva y Fase 2 furiosa bajo 55% HP
///   con abanico rotatorio de 3 proyectiles oscuros.
/// </summary>
public partial class EnemyArchDemon : EnemyFlying
{
	[ExportGroup("ArchDemon (Hechicero Aéreo Élite)")]
	[Export] public PackedScene DarkBoltScene        { get; set; }
	[Export] public float       BoltSpeed            { get; set; } = 395f;
	[Export] public float       BoltDamage           { get; set; } = 19f;
	[Export] public float       SpreadAngleDegrees   { get; set; } = 15f;
	[Export] public float       PreferredDistX       { get; set; } = 185f;
	[Export] public float       PreferredHeightAbove { get; set; } = 98f;
	[Export] public float       Phase2HealthPercent  { get; set; } = 0.55f;

	protected bool    _inPhase2           = false;
	protected Vector2 _aimDirection       = Vector2.Left;
	protected bool    _primaryVolleyFired = false;
	protected bool    _followupShotFired  = false;

	// Hiper-armadura mientras lanza su hechizo: no se corta fácilmente con golpes ligeros
	protected override bool HasSuperArmor => _state == State.Attack;

	protected override Color BaseSpriteTint =>
		_inPhase2 ? new Color(1.22f, 0.84f, 1.32f, 1f) : Colors.White;

	public override void _Ready()
	{
		base._Ready();

		if (DarkBoltScene == null)
			DarkBoltScene = GD.Load<PackedScene>("res://Scenes/Attacks/EnemyDarkBolt.tscn");

		if (_health != null)
			_health.HealthChanged += CheckPhase2;
	}

	private void CheckPhase2(float current, float max)
	{
		if (_inPhase2 || max <= 0f || current <= 0f) return;
		if (current / max <= Phase2HealthPercent)
		{
			_inPhase2       = true;
			ChaseSpeed     *= 1.18f;
			AttackCooldown *= 0.78f;
			BoltSpeed      *= 1.14f;
			EvadeCooldown   = Mathf.Max(1.15f, EvadeCooldown * 0.75f);

			if (_sprite != null)
			{
				_sprite.Modulate = new Color(1.75f, 0.55f, 1.85f, 1f);
				var tw = CreateTween();
				tw.TweenProperty(_sprite, "modulate", BaseSpriteTint, 0.45f);
			}
		}
	}

	/// <summary>
	/// Posicionamiento aéreo táctico: vuela en diagonal por encima del jugador para
	/// llover descargas oscuras rotadas en ángulo, y mantiene distancia al estar en cooldown.
	/// </summary>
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

		if (dx > 55f) _chaseSide = -1f;
		else if (dx < -55f) _chaseSide = 1f;

		SetFacingToward(playerCenter.X, deadzone: 48f);

		if (_playerInRange && _attackCdTimer <= 0f)
		{
			Velocity = Velocity.MoveToward(Vector2.Zero, Acceleration * dt);
			ChangeState(State.PreAttack);
			return;
		}

		float targetDistX  = _attackCdTimer > 0f ? PreferredDistX + 55f : PreferredDistX;
		float targetAboveY = _attackCdTimer > 0f ? PreferredHeightAbove + 35f : PreferredHeightAbove;
		Vector2 desiredPos = ClampFlightPosition(playerCenter + new Vector2(_chaseSide * targetDistX, -targetAboveY));

		Vector2 toGoal     = desiredPos - GlobalPosition;
		Vector2 dir        = toGoal.LengthSquared() > 4f ? toGoal.Normalized() : Vector2.Zero;
		Vector2 desiredVel = dir * ChaseSpeed + new Vector2(0f, Mathf.Sin(_hoverTime * HoverSpeed) * HoverAmplitude);
		Velocity = Velocity.MoveToward(desiredVel, Acceleration * dt);

		ResetBodyTilt(dt);
	}

	protected override void StatePreAttack(float dt)
	{
		Velocity = Velocity.MoveToward(Vector2.Zero, Acceleration * dt);
		_preAttackTimer += dt;

		if (_player != null)
		{
			SetFacingToward(_player.GlobalPosition.X, deadzone: 32f);
			UpdateAimTowardPlayer(leadFactor: 0f);
			ApplyCastRotation(dt);
		}

		if (_preAttackTimer >= PreAttackDuration)
		{
			_preAttackTimer = 0f;
			ChangeState(State.Attack);
		}
	}

	protected override void StateAttack(float dt)
	{
		Velocity      = Velocity.MoveToward(Vector2.Zero, Acceleration * 0.85f * dt);
		_attackTimer += dt;

		// Durante la carga inicial (f0..f6) sigue afinando la puntería 360° hacia el jugador
		if (_sprite != null && _sprite.Animation == "Attack" && _sprite.Frame < 7 && _player != null)
		{
			UpdateAimTowardPlayer(leadFactor: 0.14f);
			ApplyCastRotation(dt);
		}

		// Mantiene AttackHitbox rotado en el ángulo exacto de disparo durante f7..f11
		UpdateAttackHitboxWindow();

		// Frame 7: dispara la descarga oscura principal (1 proyectil en Fase 1, abanico de 3 en Fase 2)
		bool primaryFrame = _sprite != null && _sprite.Animation == "Attack" && _sprite.Frame >= 7;
		if (primaryFrame && !_primaryVolleyFired)
		{
			_primaryVolleyFired = true;
			FirePrimaryVolley();
		}

		// Frame 10: segundo disparo predictivo re-apuntado hacia donde te moviste!
		bool followupFrame = _sprite != null && _sprite.Animation == "Attack" && _sprite.Frame >= 10;
		if (followupFrame && !_followupShotFired)
		{
			_followupShotFired = true;
			FirePredictiveFollowup();
		}

		if (_attackFinished || _attackTimer >= AttackDuration)
		{
			_attackTimer    = 0f;
			_attackFinished = false;
			_attackCdTimer  = AttackCooldown;
			_attackHitbox?.Deactivate();

			if (CanEvade && _evadeCdTimer <= 0f)
				BeginEvade();
			else
				ChangeState(_playerInSight ? State.Chase : State.Patrol);
		}
	}

	protected override void OnEnterState(State next)
	{
		base.OnEnterState(next);
		if (next == State.PreAttack)
		{
			// Aura violeta-magenta de telegrafía clara antes de disparar
			if (_sprite != null)
				_sprite.Modulate = new Color(1.48f, 0.72f, 1.78f, 1f);
		}
		else if (next == State.Attack)
		{
			_primaryVolleyFired = false;
			_followupShotFired  = false;
			if (_player != null)
				UpdateAimTowardPlayer(leadFactor: 0.10f);
			ApplyHitboxAimRotation();
		}
	}

	protected override void OnExitState(State prev)
	{
		base.OnExitState(prev);
		if (prev == State.PreAttack && _sprite != null)
			_sprite.Modulate = BaseSpriteTint;

		if (prev == State.Attack)
		{
			if (_attackHitbox != null) _attackHitbox.Rotation = 0f;
			if (_sprite != null)
			{
				_sprite.Rotation = 0f;
				_sprite.Modulate = BaseSpriteTint;
			}
		}
	}

	private Vector2 GetCastOrigin() => GlobalPosition + new Vector2(_facingDir * 24f, -52f);

	private void UpdateAimTowardPlayer(float leadFactor)
	{
		if (_player == null) return;

		Vector2 origin = GetCastOrigin();
		Vector2 target = _player.GlobalPosition + new Vector2(0f, -40f);
		if (leadFactor > 0f && _player is CharacterBody2D body)
		{
			float dist = origin.DistanceTo(target);
			float travelTime = Mathf.Clamp(dist / Mathf.Max(BoltSpeed, 1f), 0.08f, 0.45f);
			target += body.Velocity * (travelTime * leadFactor);
		}

		Vector2 diff = target - origin;
		if (diff.LengthSquared() > 4f)
			_aimDirection = diff.Normalized();
	}

	private void ApplyCastRotation(float dt)
	{
		ApplyHitboxAimRotation();

		// Inclinación aérea sutil del cuerpo hacia el ángulo de disparo (±16° máximo)
		if (_sprite != null)
		{
			float localPitch = Mathf.Atan2(_aimDirection.Y, Mathf.Max(Mathf.Abs(_aimDirection.X), 0.1f));
			float signedTilt = _facingDir >= 0 ? localPitch : -localPitch;
			float clamped    = Mathf.Clamp(signedTilt * 0.45f, -0.28f, 0.28f);
			_sprite.Rotation = Mathf.Lerp(_sprite.Rotation, clamped, Mathf.Clamp(dt * 14f, 0f, 1f));
		}
	}

	private void ApplyHitboxAimRotation()
	{
		if (_attackHitbox == null) return;
		float localPitch = Mathf.Atan2(_aimDirection.Y, Mathf.Max(Mathf.Abs(_aimDirection.X), 0.1f));
		_attackHitbox.Rotation = _facingDir >= 0 ? localPitch : -localPitch;
	}

	private void ResetBodyTilt(float dt)
	{
		if (_sprite != null && Mathf.Abs(_sprite.Rotation) > 0.001f)
			_sprite.Rotation = Mathf.Lerp(_sprite.Rotation, 0f, Mathf.Clamp(dt * 10f, 0f, 1f));
	}

	private void FirePrimaryVolley()
	{
		if (_player != null)
			UpdateAimTowardPlayer(leadFactor: 0.16f);

		if (_inPhase2)
		{
			// Fase 2: abanico rotatorio de 3 proyectiles oscuros (-15°, 0°, +15°)
			float spreadRad = Mathf.DegToRad(SpreadAngleDegrees);
			SpawnDarkBolt(_aimDirection.Rotated(-spreadRad), BoltSpeed);
			SpawnDarkBolt(_aimDirection, BoltSpeed * 1.06f);
			SpawnDarkBolt(_aimDirection.Rotated(spreadRad), BoltSpeed);
		}
		else
		{
			// Fase 1: descarga directa rotada hacia el jugador
			SpawnDarkBolt(_aimDirection, BoltSpeed);
		}
	}

	private void FirePredictiveFollowup()
	{
		if (_player == null) return;
		// Re-apunta en 360° al jugador con ligera predicción de movimiento
		UpdateAimTowardPlayer(leadFactor: _inPhase2 ? 0.34f : 0.24f);
		ApplyHitboxAimRotation();
		SpawnDarkBolt(_aimDirection, BoltSpeed * (_inPhase2 ? 1.15f : 1.08f));
	}

	private void SpawnDarkBolt(Vector2 dir, float speed)
	{
		if (DarkBoltScene == null) return;

		Vector2 unitDir = dir.LengthSquared() > 0.001f ? dir.Normalized() : new Vector2(_facingDir, 0f);
		Vector2 spawnPos = GetCastOrigin() + unitDir * 14f;

		var node = DarkBoltScene.Instantiate<Node2D>();
		if (node is Projectile p)
		{
			p.OwnerTag           = "enemy";
			p.Shooter            = this;
			p.ReflectToShooter   = true;
			p.Damage             = _inPhase2 ? Mathf.Round(BoltDamage * 1.15f) : BoltDamage;
			p.PostureDmg         = _inPhase2 ? 22f : 18f;
			p.Speed              = speed;
			p.ArcGravity         = 0f;
			p.RotateWithVelocity = true;
			p.CustomVelocity     = unitDir * speed;
			p.Direction          = unitDir.X >= 0f ? 1f : -1f;
			p.CollisionLayer     = 64u; // EnemyHitbox (layer 7)
			p.CollisionMask      = 9u;  // World (layer 1) + PlayerHurtbox (layer 4)
		}

		Node parent = GetTree()?.CurrentScene ?? GetParent();
		parent.AddChild(node);
		node.GlobalPosition = spawnPos;
	}
}
