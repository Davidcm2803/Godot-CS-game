using Godot;

/// <summary>
/// Enemigo volador (Murciélago). Hereda EnemyAI sin gravedad, patrulla
/// flotando con un suave vaivén y persigue al jugador en X e Y dentro de
/// un rango relativo a su altura inicial.
/// </summary>
public partial class EnemyFlying : EnemyAI
{
	[ExportGroup("Flying")]
	[Export] public float MinHeightOffset { get; set; } = -120f;
	[Export] public float MaxHeightOffset { get; set; } = 140f;
	[Export] public float HoverAmplitude  { get; set; } = 18f;
	[Export] public float HoverSpeed      { get; set; } = 3.2f;

	private float _spawnY    = 0f;
	private float _hoverTime = 0f;

	public override void _Ready()
	{
		base._Ready();
		_spawnY = GlobalPosition.Y;
	}

	protected override void ApplyGravity(float dt)
	{
		// Un volador no cae.
	}

	protected override void StatePatrol(float dt)
	{
		_hoverTime += dt;
		base.StatePatrol(dt);
		Velocity = new Vector2(Velocity.X, Mathf.Sin(_hoverTime * HoverSpeed) * HoverAmplitude);
	}

	protected override void StateIdle(float dt)
	{
		_hoverTime += dt;
		base.StateIdle(dt);
		Velocity = new Vector2(0f, Mathf.Sin(_hoverTime * HoverSpeed) * HoverAmplitude);
	}

	protected override void StateChase(float dt)
	{
		if (_player == null || !_playerInSight)
		{
			ChangeState(State.Patrol);
			return;
		}

		float dx = _player.GlobalPosition.X - GlobalPosition.X;
		if (Mathf.Abs(dx) > 14f)
		{
			_facingDir = dx > 0 ? 1 : -1;
			UpdateSpriteFacing();
		}

		if (_playerInRange)
		{
			Velocity = Vector2.Zero;
			if (_attackCdTimer <= 0f)
				ChangeState(State.PreAttack);
			return;
		}

		float minY    = _spawnY + MinHeightOffset;
		float maxY    = _spawnY + MaxHeightOffset;
		float targetY = Mathf.Clamp(_player.GlobalPosition.Y - 40f, minY, maxY);
		float dy      = targetY - GlobalPosition.Y;

		float vx = Mathf.Abs(dx) > 14f ? Mathf.Sign(dx) * ChaseSpeed : 0f;
		float vy = Mathf.Abs(dy) > 8f  ? Mathf.Sign(dy) * (ChaseSpeed * 0.75f) : 0f;
		Velocity = new Vector2(vx, vy);
	}
}
