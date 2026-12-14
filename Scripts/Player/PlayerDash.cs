using Godot;

/// <summary>
/// Parte parcial de PlayerController: dash ágil estilo indie.
/// Cubre DashDistance en 0.24s acelerando la animación de rayo, atraviesa enemigos
/// con i-frames pero frena limpiamente contra paredes y suelo sólido.
/// </summary>
public partial class PlayerController
{
	[ExportGroup("Dash")]
	[Export] public float DashDistance { get; set; } = 240f;  // px totales que recorre el dash
	[Export] public float DashDuration { get; set; } = 0.24f; // corto, rápido y responsivo
	[Export] public float DashCooldown { get; set; } = 0.55f;
	[Export] public float DashSpeed    { get; set; }
	// Capa física de enemigos (layer 3 = EnemyBody)
	[Export] public int DashEnemyCollisionLayer { get; set; } = 3;

	private float _dashTimer;
	private float _dashCdTimer;
	private float _dashDirX = 1f;
	private uint  _dashOriginalMask;

	private void StateDashing(float dt)
	{
		Velocity    = new Vector2(_dashDirX * DashSpeed, 0f);
		_dashTimer += dt;

		// Solo frena por pared si choca DE FRENTE en la dirección del dash
		// (despegarse de una pared a tu espalda ya no corta el dash en el frame 1)
		bool hitFrontWall = IsOnWall() && (GetWallNormal().X * _dashDirX < -0.5f);
		if (_dashTimer >= DashDuration || hitFrontWall)
		{
			_dashTimer = 0f;
			EndDash();
			ChangeState(IsOnFloor() ? State.Idle : State.Falling);
		}
	}

	private void BeginDash()
	{
		float dir    = GetMoveInput();
		_dashDirX    = dir != 0 ? dir : _facingDir;
		_dashTimer   = 0f;
		_dashCdTimer = DashCooldown;

		DashSpeed = DashDuration > 0f ? DashDistance / DashDuration : 1000f;

		// Acelera la animación de Dash (22 frames) para que coincida exacto con DashDuration (0.24s)
		var frames = _sprite.SpriteFrames;
		if (frames != null && frames.HasAnimation("Dash"))
		{
			float fps     = (float)frames.GetAnimationSpeed("Dash");
			int   cnt     = frames.GetFrameCount("Dash");
			float animDur = fps > 0f ? cnt / fps : DashDuration;
			_sprite.SpeedScale = DashDuration > 0f ? Mathf.Clamp(animDur / DashDuration, 1f, 4f) : 1f;
		}

		_hurtbox.SetInvincible(DashDuration + 0.08f);
		_dashOriginalMask = CollisionMask;
		// Solo desactiva colisión contra enemigos (layer 3); mantiene World (layer 1)
		SetCollisionMaskValue(DashEnemyCollisionLayer, false);

		ChangeState(State.Dashing);
	}

	private void EndDash()
	{
		CollisionMask = _dashOriginalMask;
		if (_sprite != null)
			_sprite.SpeedScale = 1.0f;
	}
}
