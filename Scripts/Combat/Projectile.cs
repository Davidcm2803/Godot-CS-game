using Godot;

/// <summary>
/// Projectile.cs
/// Proyectil reutilizable para jugador (Onda) y enemigos (Flecha con arco balístico).
/// Soporta:
///   - Distancia máxima (MaxDistance) para que no atraviese todo el mapa.
///   - Gravedad y velocidad vertical inicial (Gravity / InitialVelocityY) para flechas con caída en arco.
///   - Rotación automática siguiendo la trayectoria (RotateWithVelocity).
///   - Sprite2D o AnimatedSprite2D.
/// </summary>
public partial class Projectile : Area2D
{
	[Export] public float  Speed              { get; set; } = 400f;
	[Export] public float  ArcGravity         { get; set; } = 0f;
	[Export] public float  InitialVelocityY   { get; set; } = 0f;
	[Export] public float  MaxDistance        { get; set; } = 340f;
	[Export] public float  Damage             { get; set; } = 15f;
	[Export] public float  PostureDmg         { get; set; } = 10f;
	[Export] public float  Lifetime           { get; set; } = 2.5f;
	[Export] public bool   RotateWithVelocity { get; set; } = false;
	/// <summary>Bando que disparó el proyectil; golpea Hurtboxes con otro OwnerTag.</summary>
	[Export] public string OwnerTag           { get; set; } = "player";

	// Dirección de viaje: 1 = derecha, -1 = izquierda (la setea quien dispara)
	public float Direction { get; set; } = 1f;

	public bool IsDeflected => _dead;

	private Vector2          _velocity;
	private float            _timer            = 0f;
	private float            _distanceTraveled = 0f;
	private bool             _dead             = false;
	private bool             _bouncingAway     = false;
	private AnimatedSprite2D _animSprite;
	private Sprite2D         _staticSprite;

	public override void _Ready()
	{
		_animSprite   = GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
		_staticSprite = GetNodeOrNull<Sprite2D>("Sprite2D");

		_velocity = new Vector2(Direction * Speed, InitialVelocityY);

		if (RotateWithVelocity)
		{
			Rotation = _velocity.Angle();
		}
		else
		{
			if (_animSprite   != null) _animSprite.FlipH   = Direction < 0;
			if (_staticSprite != null) _staticSprite.FlipH = Direction < 0;
		}

		_animSprite?.Play("Fly");

		AreaEntered += OnAreaEntered;
		BodyEntered += OnBodyEntered;
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;

		if (_bouncingAway)
		{
			_velocity.Y += 720f * dt;
			Position    += _velocity * dt;
			Rotation    += (-Direction) * 14f * dt;
			return;
		}

		if (_dead) return;

		if (ArcGravity != 0f)
			_velocity.Y += ArcGravity * dt;

		Vector2 step = _velocity * dt;
		Position          += step;
		_distanceTraveled += step.Length();

		if (RotateWithVelocity && _velocity.LengthSquared() > 1f)
			Rotation = _velocity.Angle();

		_timer += dt;
		if (_timer >= Lifetime || (MaxDistance > 0f && _distanceTraveled >= MaxDistance))
			Destroy();
	}

	private void OnAreaEntered(Area2D area)
	{
		if (_dead) return;
		if (area is Hurtbox hurtbox && hurtbox.OwnerTag != OwnerTag)
		{
			hurtbox.ReceiveHit(Damage, PostureDmg, GlobalPosition);
			Destroy();
		}
	}

	private void OnBodyEntered(Node2D body)
	{
		if (_dead) return;
		if (body.IsInGroup(OwnerTag)) return;   // ignora al dueño
		if (body.IsInGroup("platform")) return; // atraviesa plataformas saltables
		Destroy();
	}

	/// <summary>
	/// Llamado por PlayerParry al desviar un proyectil enemigo.
	/// Desactiva colisiones al instante (no daña ni paraliza al arquero) y lo hace
	/// rebotar con destello dorado antes de desaparecer.
	/// </summary>
	public void Deflect()
	{
		if (_dead) return;
		_dead         = true;
		_bouncingAway = true;

		SetDeferred(Area2D.PropertyName.Monitoring,  false);
		SetDeferred(Area2D.PropertyName.Monitorable, false);

		_velocity = new Vector2(-Direction * Mathf.Max(Speed * 0.55f, 180f), -220f);
		Modulate  = new Color(1.8f, 1.55f, 0.7f, 1f);

		var tw = CreateTween();
		tw.TweenProperty(this, "modulate:a", 0f, 0.24f);
		tw.TweenCallback(Callable.From(QueueFree));
	}

	private void Destroy()
	{
		if (_dead) return;
		_dead = true;

		SetDeferred(Area2D.PropertyName.Monitoring,  false);
		SetDeferred(Area2D.PropertyName.Monitorable, false);

		if (_animSprite != null && _animSprite.SpriteFrames != null && _animSprite.SpriteFrames.HasAnimation("Hit"))
		{
			_animSprite.Play("Hit");
			_animSprite.AnimationFinished += QueueFree;
		}
		else
		{
			QueueFree();
		}
	}
}
