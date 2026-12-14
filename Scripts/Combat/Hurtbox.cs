using Godot;

/// <summary>
/// Hurtbox.cs
/// Va en un Area2D que puede recibir daño. Delega en HealthSystem y
/// PostureSystem del padre (el personaje).
///
/// CAPAS: el hurtbox solo necesita estar en su layer (no monitorea nada):
///   Hurtbox del jugador : layer 4 (PlayerHurtbox)  mask 0
///   Hurtbox del enemigo : layer 5 (EnemyHurtbox)   mask 0
/// </summary>
public partial class Hurtbox : Area2D
{
	[Signal] public delegate void HitReceivedEventHandler(float damage, Vector2 hitPosition);

	/// Debe coincidir con el dueño: "player" o "enemy".
	[Export] public string OwnerTag  { get; set; } = "player";
	[Export] public bool   DebugLogs { get; set; } = false;

	/// <summary>
	/// Hook opcional: si devuelve true el golpe se cancela (ej. el jugador
	/// esta en la ventana de parry). Recibe el Hitbox atacante (null si el
	/// golpe viene de un proyectil u otra fuente).
	/// </summary>
	public System.Func<Hitbox, bool> HitInterceptor { get; set; }

	private HealthSystem  _health;
	private PostureSystem _posture;

	private float _invincibleTimer = 0f;

	public bool IsInvincible => _invincibleTimer > 0f;

	public override void _Ready()
	{
		Monitoring  = false;
		Monitorable = true;

		_health  = GetParent().GetNodeOrNull<HealthSystem>("HealthSystem");
		_posture = GetParent().GetNodeOrNull<PostureSystem>("PostureSystem");

		if (_health  == null) GD.PrintErr($"[Hurtbox] No hay HealthSystem en {GetParent().Name}");
		if (_posture == null) GD.PrintErr($"[Hurtbox] No hay PostureSystem en {GetParent().Name}");
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_invincibleTimer > 0f)
			_invincibleTimer -= (float)delta;
	}

	/// <summary>Lo llama el Hitbox (o un proyectil) cuando el golpe conecta.</summary>
	public void ReceiveHit(float damage, float postureDamage, Vector2 hitPosition, Hitbox source = null)
	{
		if (IsInvincible)
		{
			if (DebugLogs) GD.Print($"[Hurtbox:{OwnerTag}] ignorado: invencible");
			return;
		}

		if (HitInterceptor != null && HitInterceptor(source))
		{
			if (DebugLogs) GD.Print($"[Hurtbox:{OwnerTag}] golpe interceptado (parry)");
			return;
		}

		_health?.TakeDamage(damage);
		_posture?.AddPostureDamage(postureDamage);
		if (DebugLogs) GD.Print($"[Hurtbox:{OwnerTag}] daño aplicado: {damage}");

		EmitSignal(SignalName.HitReceived, damage, hitPosition);
	}

	/// <summary>Da i-frames (dash, despues de un parry, etc).</summary>
	public void SetInvincible(float duration)
	{
		_invincibleTimer = Mathf.Max(_invincibleTimer, duration);
	}
}
