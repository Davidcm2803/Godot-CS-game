using Godot;

/// <summary>
/// Parte parcial de PlayerController: parry estilo Sekiro.
/// Se activa AL INSTANTE al pulsar Q (0s de startup delay) durante 0.32s.
/// Un parry exitoso cancela el golpe, mete gran daño de postura al enemigo,
/// da i-frames, destello dorado, hit-freeze y resetea el cooldown para encadenar parries.
/// </summary>
public partial class PlayerController
{
	[ExportGroup("Parry")]
	[Export] public float ParryWindowStart { get; set; } = 0.00f;  // instantáneo al pulsar Q
	[Export] public float ParryWindowEnd   { get; set; } = 0.32f;  // ventana activa generosa y precisa
	[Export] public float ParryDuration    { get; set; } = 0.42f;  // duración total corta y ágil
	[Export] public float ParryCooldown    { get; set; } = 0.25f;  // cooldown si fallás (0 si acertás)
	[Export] public float ParryPostureDmg  { get; set; } = 55f;
	[Export] public float ParryFreezeTime  { get; set; } = 0.10f;

	private float _parryTimer;
	private float _parryCdTimer;
	private bool  _parryActive = false;

	private void StateParrying(float dt)
	{
		Velocity = new Vector2(Mathf.MoveToward(Velocity.X, 0f, MoveSpeed * dt * 8f), Velocity.Y);
		ApplyGravity(dt);
		_parryTimer += dt;

		if (_parryTimer >= ParryWindowEnd && _parryActive)
		{
			_parryActive = false;
			_parryBox.SetDeferred(Area2D.PropertyName.Monitoring,  false);
			_parryBox.SetDeferred(Area2D.PropertyName.Monitorable, false);
		}

		if (_parryTimer >= ParryDuration)
		{
			_parryTimer = 0f;
			ChangeState(IsOnFloor() ? State.Idle : State.Falling);
		}
	}

	private void BeginParry()
	{
		_attackHitbox?.Deactivate();
		_attackHitboxB?.Deactivate();

		_parryTimer   = 0f;
		_parryCdTimer = ParryCooldown;

		// Ventana de parry activa AL INSTANTE (frame 0)
		_parryActive = true;
		_parryBox.SetDeferred(Area2D.PropertyName.Monitoring,  true);
		_parryBox.SetDeferred(Area2D.PropertyName.Monitorable, true);

		ChangeState(State.Parrying);
		if (_sprite != null)
		{
			_sprite.SpeedScale = 1.6f; // animación más ágil acorde a 0.42s
			_sprite.Play("Parry");
		}
	}

	private void OnParryBoxAreaEntered(Area2D area)
	{
		if (!_parryActive) return;
		if (area is not Hitbox enemyHitbox) return;
		if (enemyHitbox.OwnerTag == "player") return;

		ExecuteParry(enemyHitbox);
	}

	/// <summary>
	/// Hook llamado por Hurtbox.ReceiveHit antes de aplicar daño.
	/// Garantiza que ningún golpe entre durante la ventana activa de parry.
	/// </summary>
	private bool InterceptHitForParry(Hitbox source)
	{
		if (!_parryActive) return false;
		ExecuteParry(source);
		return true;
	}

	private void ExecuteParry(Hitbox enemyHitbox)
	{
		_parryActive  = false;
		_parryCdTimer = 0f; // permite encadenar parries al instante
		_parryBox.SetDeferred(Area2D.PropertyName.Monitoring,  false);
		_parryBox.SetDeferred(Area2D.PropertyName.Monitorable, false);

		if (enemyHitbox != null)
		{
			var posture = enemyHitbox.GetParent()?.GetNodeOrNull<PostureSystem>("PostureSystem");
			posture?.AddParryPostureDamage(ParryPostureDmg);
			enemyHitbox.Deactivate();
		}

		_hurtbox.SetInvincible(0.45f);
		_hitFreezeTimer = ParryFreezeTime;
		_parryTimer     = 0f;

		if (_sprite != null)
		{
			_sprite.SpeedScale = 1.0f;
			_sprite.Modulate   = new Color(1.5f, 1.35f, 0.7f, 1f); // destello dorado de parry
			var tw = CreateTween();
			tw.TweenProperty(_sprite, "modulate", Colors.White, 0.22f);
		}

		ChangeState(IsOnFloor() ? State.Idle : State.Falling);
	}
}
