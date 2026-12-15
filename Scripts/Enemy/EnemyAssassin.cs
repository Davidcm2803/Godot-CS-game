using Godot;

/// <summary>
/// EnemyAssassin.cs
/// Subclase POO de EnemyAI para asesinos veloces tipo ninja (ej. NightBorne).
/// - El más rápido del juego en patrulla y persecución.
/// - Deja una estela de sombras violetas al esprintar persiguiendo o al arremeter.
/// - Mantiene histéresis amplia bajo plataformas para jamás vibrar ni duplicarse en el sitio.
/// - Cooldown corto y arremetida que respeta la distancia mínima de duelo.
/// </summary>
public partial class EnemyAssassin : EnemyAI
{
	[ExportGroup("Assassin (Ninja)")]
	[Export] public float LungeSpeed          { get; set; } = 250f;
	[Export] public float LungeDuration       { get; set; } = 0.14f;
	[Export] public bool  EnableShadowTrail   { get; set; } = true;
	[Export] public float ShadowSpawnInterval { get; set; } = 0.065f;
	[Export] public float ShadowFadeDuration  { get; set; } = 0.19f;

	private float _shadowTimer    = 0f;
	private float _sprintRunTime  = 0f;

	protected override void StateChase(float dt)
	{
		if (IsTutorialDummy)
		{
			_sprintRunTime = 0f;
			RunTutorialStandby();
			return;
		}

		if (_player == null || !_playerInSight)
		{
			_sprintRunTime = 0f;
			ChangeState(State.Patrol);
			return;
		}

		if (_playerInRange)
		{
			_chaseHolding  = true;
			_sprintRunTime = 0f;
			Velocity       = new Vector2(0f, Velocity.Y);
			SetFacingToward(_player.GlobalPosition.X);

			if (_attackCdTimer <= 0f)
				ChangeState(State.PreAttack);
			return;
		}

		float chaseDir    = _player.GlobalPosition.X - GlobalPosition.X;
		float absDx       = Mathf.Abs(chaseDir);
		bool  playerAbove = _player.GlobalPosition.Y < GlobalPosition.Y - 65f;

		// Histéresis amplia cuando el jugador está arriba en una plataforma:
		// se detiene limpio a esperar sin correr de lado a lado ni parpadear.
		float stopDist   = playerAbove ? 96f : Mathf.Max(MinPlayerSpacingX, 76f);
		float resumeDist = stopDist + (playerAbove ? 42f : 24f);

		if (absDx <= stopDist)
			_chaseHolding = true;
		else if (absDx >= resumeDist)
			_chaseHolding = false;

		if (_chaseHolding)
		{
			_sprintRunTime = 0f;
			Velocity       = new Vector2(Mathf.MoveToward(Velocity.X, 0f, ChaseSpeed * dt * 12f), Velocity.Y);
			SetFacingToward(_player.GlobalPosition.X, deadzone: playerAbove ? 72f : 38f);
			return;
		}

		SetFacingToward(_player.GlobalPosition.X, deadzone: playerAbove ? 72f : 38f);

		// Aceleración explosiva tipo ninja al cerrar distancia
		float closeBoost = Mathf.Clamp(1f - (absDx / Mathf.Max(AggroRange, 1f)), 0f, 1f);
		float speed      = ChaseSpeed * (1f + closeBoost * 0.55f);

		Velocity        = new Vector2(_facingDir * speed, Velocity.Y);
		_sprintRunTime += dt;

		// Estela intencional de sombra ninja solo cuando esprinta de verdad (nunca quieto/girando)
		if (EnableShadowTrail && _sprintRunTime >= 0.08f && Mathf.Abs(Velocity.X) >= ChaseSpeed * 0.90f)
			TickShadowTrail(dt);
	}

	protected override void StateAttack(float dt)
	{
		// Arremetida corta hacia adelante (desactivada en dummies de tutorial para quedarse en su sitio)
		float safeGap = Mathf.Max(MinPlayerSpacingX, 76f);
		bool tooClose = IsTutorialDummy || (_player != null && Mathf.Abs(_player.GlobalPosition.X - GlobalPosition.X) <= safeGap);
		if (_attackTimer < LungeDuration && !tooClose)
		{
			Velocity = new Vector2(_facingDir * LungeSpeed, Velocity.Y);
			if (EnableShadowTrail)
				TickShadowTrail(dt);
		}
		else
		{
			Velocity = new Vector2(Mathf.MoveToward(Velocity.X, 0f, LungeSpeed * dt * 9f), Velocity.Y);
		}

		_attackTimer += dt;
		UpdateAttackHitboxWindow();

		if (_attackFinished || _attackTimer >= AttackDuration)
		{
			_attackTimer    = 0f;
			_attackFinished = false;
			_attackCdTimer  = AttackCooldown;
			_attackHitbox?.Deactivate();

			ChangeState(_playerInSight ? State.Chase : State.Patrol);
		}
	}

	protected override void OnExitState(State prev)
	{
		base.OnExitState(prev);
		if (prev == State.Chase)
		{
			_sprintRunTime = 0f;
			_shadowTimer   = 0f;
		}
	}

	private void TickShadowTrail(float dt)
	{
		_shadowTimer -= dt;
		if (_shadowTimer > 0f) return;
		_shadowTimer = ShadowSpawnInterval;

		if (_sprite?.SpriteFrames == null) return;
		string anim = _sprite.Animation.ToString();
		if (!_sprite.SpriteFrames.HasAnimation(anim)) return;
		int count = _sprite.SpriteFrames.GetFrameCount(anim);
		if (count <= 0) return;

		Texture2D tex = _sprite.SpriteFrames.GetFrameTexture(anim, Mathf.Clamp(_sprite.Frame, 0, count - 1));
		if (tex == null) return;

		Node parent = GetParent();
		if (parent == null) return;

		var ghost = new Sprite2D
		{
			Texture  = tex,
			Centered = _sprite.Centered,
			Offset   = _sprite.Offset,
			FlipH    = _sprite.FlipH,
			Scale    = _sprite.Scale,
			ZIndex   = ZIndex - 1,
			Modulate = new Color(0.48f, 0.20f, 0.90f, 0.40f)
		};
		parent.AddChild(ghost);
		ghost.GlobalPosition = _sprite.GlobalPosition;

		var tw = ghost.CreateTween();
		tw.TweenProperty(ghost, "modulate:a", 0f, ShadowFadeDuration);
		tw.TweenCallback(Callable.From(ghost.QueueFree));
	}
}
