using Godot;

/// <summary>
/// Parte parcial de PlayerController: parry estilo Sekiro.
/// - Se activa al instante (frame 0) durante 0.34s.
/// - Reproduce la animación completa de "Parry" sin cortarla al acertar (mantiene
///   la pose de desvío durante el hit-freeze y permite cancelar inmediatamente en ataque/parry/dash).
/// - Al acertar: PARALIZA al enemigo (OnParried -> State.Stunned), mete 55 de postura,
///   también desvía flechas enemigas y resetea el cooldown para encadenar parries.
/// </summary>
public partial class PlayerController
{
	[Signal] public delegate void ParrySucceededEventHandler();

	[ExportGroup("Parry")]
	[Export] public float ParryWindowStart  { get; set; } = 0.00f;
	[Export] public float ParryWindowEnd    { get; set; } = 0.34f;
	[Export] public float ParryDuration     { get; set; } = 0.50f;
	[Export] public float ParryCooldown     { get; set; } = 0.22f;
	[Export] public float ParryPostureDmg   { get; set; } = 55f;
	[Export] public float ParrySelfRecover  { get; set; } = 20f;
	[Export] public float ParryStunDuration { get; set; } = 1.50f;
	[Export] public float ParryFreezeTime   { get; set; } = 0.12f;

	private float _parryTimer;
	private float _parryCdTimer;
	private bool  _parryActive    = false;
	private bool  _parrySucceeded = false;
	private float _parryFollowup  = 0f;

	private void StateParrying(float dt)
	{
		Velocity = new Vector2(Mathf.MoveToward(Velocity.X, 0f, MoveSpeed * dt * 8f), Velocity.Y);
		ApplyGravity(dt);
		_parryTimer += dt;

		// Tras un parry exitoso, deja correr los frames finales de la animación "Parry"
		// para que se vea nítida la pose de bloqueo/desvío antes de volver a Idle.
		if (_parrySucceeded)
		{
			_parryFollowup -= dt;
			if (_parryFollowup <= 0f)
			{
				_parrySucceeded = false;
				_parryTimer     = 0f;
				if (_sprite != null) _sprite.SpeedScale = 1.0f;
				ChangeState(IsOnFloor() ? State.Idle : State.Falling);
			}
			return;
		}

		// Chequea áreas que YA estaban solapando con ParryBox al activarse
		// (garantiza que un golpe que arrancó en el mismo frame sea parreado al 100%)
		if (_parryActive && _parryBox.Monitoring)
		{
			foreach (var area in _parryBox.GetOverlappingAreas())
			{
				OnParryBoxAreaEntered(area);
				if (!_parryActive) return;
			}
		}

		if (_parryTimer >= ParryWindowEnd && _parryActive)
		{
			_parryActive = false;
			_parryBox.SetDeferred(Area2D.PropertyName.Monitoring,  false);
			_parryBox.SetDeferred(Area2D.PropertyName.Monitorable, false);
		}

		if (_parryTimer >= ParryDuration)
		{
			_parryTimer = 0f;
			if (_sprite != null) _sprite.SpeedScale = 1.0f;
			ChangeState(IsOnFloor() ? State.Idle : State.Falling);
		}
	}

	private void BeginParry()
	{
		_attackHitbox?.Deactivate();
		_attackHitboxB?.Deactivate();
		_attackFinished = false;

		// Permite voltear instantáneamente hacia la dirección presionada al iniciar parry
		GetMoveInput();

		_parryTimer     = 0f;
		_parrySucceeded = false;
		_parryFollowup  = 0f;
		_parryCdTimer   = ParryCooldown;

		// Ventana de parry activa AL INSTANTE (frame 0)
		_parryActive = true;
		_parryBox.SetDeferred(Area2D.PropertyName.Monitoring,  true);
		_parryBox.SetDeferred(Area2D.PropertyName.Monitorable, true);

		// Fuerza reinicio limpio de la animación "Parry" incluso al encadenar parries
		_state = State.Parrying;
		if (_sprite != null)
		{
			_sprite.SpeedScale    = 1.25f;
			_sprite.Scale         = new Vector2(1.10f, 1.10f);
			_sprite.Frame         = 0;
			_sprite.FrameProgress = 0f;
			_sprite.Play("Parry");
		}
		ApplySpriteOffset();
	}

	private void OnParryBoxAreaEntered(Area2D area)
	{
		if (!_parryActive) return;

		// 1) Parry a golpe cuerpo a cuerpo (Hitbox enemigo):
		//    SOLO si el hitbox del arma está ACTIVO en sus frames exactos de impacto.
		//    Nunca parrea ni reinicia enemigos que apenas están cargando su animación!
		if (area is Hitbox enemyHitbox && enemyHitbox.OwnerTag != "player")
		{
			if (!enemyHitbox.IsActive) return;
			if (enemyHitbox.GetParent() is EnemyAI attacker && !attacker.IsAttackHitActive)
				return;

			ExecuteParry(enemyHitbox);
			return;
		}

		// 2) Parry a flecha / proyectil enemigo (desvía la flecha sin paralizar al arquero)
		if (area is Projectile proj && proj.OwnerTag != "player" && !proj.IsDeflected)
		{
			proj.Deflect();
			ExecuteParry(null);
		}
	}

	/// <summary>
	/// Hook llamado por Hurtbox.ReceiveHit antes de aplicar daño.
	/// Garantiza que ningún golpe entre durante la ventana activa de parry.
	/// </summary>
	private bool InterceptHitForParry(Hitbox source)
	{
		if (!_parryActive) return false;

		// Si el golpe viene de un arma cuerpo a cuerpo, confirma que esté en su ventana activa
		if (source != null)
		{
			if (!source.IsActive) return false;
			if (source.GetParent() is EnemyAI attacker && !attacker.IsAttackHitActive)
				return false;
		}

		// Si source == null (proyectil), desvía sin paralizar a quien disparó
		ExecuteParry(source);
		return true;
	}

	private void ExecuteParry(Hitbox enemyHitbox)
	{
		_parryActive    = false;
		_parrySucceeded = true;
		_parryFollowup  = 0.24f; // deja ver los frames de desvío sin cortar la animación
		_parryCdTimer   = 0f;    // permite encadenar parries al instante

		_parryBox.SetDeferred(Area2D.PropertyName.Monitoring,  false);
		_parryBox.SetDeferred(Area2D.PropertyName.Monitorable, false);

		// Recompensa de precisión estilo Sekiro: recupera parte de tu propia postura
		_posture?.RecoverPosture(ParrySelfRecover);

		// Paraliza e interrumpe inmediatamente al enemigo atacante (solo cuerpo a cuerpo)
		if (enemyHitbox != null)
		{
			enemyHitbox.Deactivate();
			if (enemyHitbox.GetParent() is EnemyAI enemy)
			{
				enemy.OnParried(ParryPostureDmg, ParryStunDuration, GlobalPosition);
			}
			else
			{
				var posture = enemyHitbox.GetParent()?.GetNodeOrNull<PostureSystem>("PostureSystem");
				posture?.AddParryPostureDamage(ParryPostureDmg);
			}
		}

		_hurtbox.SetInvincible(0.50f);
		_hitFreezeTimer = ParryFreezeTime;

		// Muestra claramente el frame de impacto del parry + destello dorado
		if (_sprite != null)
		{
			_sprite.SpeedScale    = 1.0f;
			if (_sprite.Animation != "Parry")
				_sprite.Play("Parry");
			_sprite.Frame         = 4;
			_sprite.FrameProgress = 0f;
			_sprite.Modulate      = new Color(1.65f, 1.45f, 0.72f, 1f);
			var tw = CreateTween();
			tw.TweenProperty(_sprite, "modulate", Colors.White, 0.26f);
		}

		EmitSignal(SignalName.ParrySucceeded);
	}
}
