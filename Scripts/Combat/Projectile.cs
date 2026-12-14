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
	[Export] public string OwnerTag                 { get; set; } = "player";
	/// <summary>Si true, al hacerle Parry el proyectil se refleja de vuelta hacia quien lo disparó.</summary>
	[Export] public bool   ReflectToShooter         { get; set; } = false;
	[Export] public float  ReflectedSpeedMultiplier { get; set; } = 1.45f;
	[Export] public float  ReflectedDamageMultiplier{ get; set; } = 1.65f;
	[Export] public float  ReflectedHomingTurnRate  { get; set; } = 5.5f;

	// Dirección de viaje: 1 = derecha, -1 = izquierda (la setea quien dispara)
	public float Direction { get; set; } = 1f;
	// Velocidad 2D libre opcional (ej. disparos diagonales/360° del ArchDemon). Si != Zero tiene prioridad.
	public Vector2 CustomVelocity { get; set; } = Vector2.Zero;
	// Referencia opcional al nodo que disparó este proyectil (usada por ReflectToShooter al parrear)
	public Node2D  Shooter        { get; set; } = null;

	public bool IsDeflected => _dead || _reflected;

	private Vector2          _velocity;
	private float            _timer            = 0f;
	private float            _distanceTraveled = 0f;
	private bool             _dead             = false;
	private bool             _reflected        = false;
	private bool             _bouncingAway     = false;
	private AnimatedSprite2D _animSprite;
	private Sprite2D         _staticSprite;

	public override void _Ready()
	{
		_animSprite   = GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
		_staticSprite = GetNodeOrNull<Sprite2D>("Sprite2D");

		if (CustomVelocity != Vector2.Zero)
		{
			_velocity = CustomVelocity;
			Direction = _velocity.X >= 0f ? 1f : -1f;
		}
		else
		{
			_velocity = new Vector2(Direction * Speed, InitialVelocityY);
		}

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

		// Si fue reflejado por Parry hacia quien lo lanzó, corrige suavemente su rumbo en el aire
		if (_reflected && Shooter != null && IsInstanceValid(Shooter))
		{
			Vector2 toShooter = (Shooter.GlobalPosition + new Vector2(0f, -48f)) - GlobalPosition;
			if (toShooter.LengthSquared() > 16f)
			{
				float curSpeed = _velocity.Length();
				float curAngle = _velocity.Angle();
				float dstAngle = toShooter.Angle();
				float newAngle = Mathf.LerpAngle(curAngle, dstAngle, Mathf.Clamp(ReflectedHomingTurnRate * dt, 0f, 1f));
				_velocity = Vector2.Right.Rotated(newAngle) * curSpeed;
			}
		}
		else if (ArcGravity != 0f)
		{
			_velocity.Y += ArcGravity * dt;
		}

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
			bool landed = hurtbox.ReceiveHit(Damage, PostureDmg, GlobalPosition);
			// Si el jugador parreó el golpe justo en el frame 0 sobre el Hurtbox y este proyectil
			// es reflejable (ArchDemon), lo devolvemos hacia quien lo disparó en vez de destruirlo!
			if (hurtbox.LastHitWasIntercepted && ReflectToShooter && !_reflected)
			{
				Deflect();
				return;
			}
			if (landed || hurtbox.LastHitWasIntercepted)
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
	/// - Si ReflectToShooter == true (ej. descarga oscura del ArchDemon): invierte bando/capas,
	///   potencia velocidad y daño, se tiñe de dorado y vuela directo de vuelta hacia su lanzador.
	/// - Si ReflectToShooter == false (ej. flecha del Ratcher): apaga colisiones y rebota
	///   visualmente en dorado sin paralizar ni dañar al arquero.
	/// </summary>
	public void Deflect()
	{
		if (_dead || _reflected) return;

		if (ReflectToShooter)
		{
			_reflected        = true;
			_timer            = 0f;
			_distanceTraveled = 0f;

			// Cambia al bando del jugador (PlayerHitbox layer 6, mask World + EnemyHurtbox = 17)
			OwnerTag = "player";
			SetDeferred(Area2D.PropertyName.CollisionLayer, 32u);
			SetDeferred(Area2D.PropertyName.CollisionMask,  17u);

			Vector2 returnDir;
			if (Shooter != null && IsInstanceValid(Shooter))
			{
				Vector2 toShooter = (Shooter.GlobalPosition + new Vector2(0f, -48f)) - GlobalPosition;
				returnDir = toShooter.LengthSquared() > 4f ? toShooter.Normalized() : -_velocity.Normalized();
			}
			else
			{
				returnDir = _velocity.LengthSquared() > 1f
					? (-_velocity.Normalized())
					: new Vector2(-Direction, 0f);
			}

			float returnSpeed = Mathf.Max(Speed, _velocity.Length()) * ReflectedSpeedMultiplier;
			_velocity         = returnDir * returnSpeed;
			Direction         = _velocity.X >= 0f ? 1f : -1f;
			ArcGravity        = 0f;
			Damage           *= ReflectedDamageMultiplier;
			PostureDmg       *= 1.8f;

			if (RotateWithVelocity && _velocity.LengthSquared() > 1f)
				Rotation = _velocity.Angle();

			// Brillo dorado-eléctrico para distinguir el contraataque reflejado
			Modulate = new Color(1.85f, 1.55f, 0.55f, 1f);
			Scale   *= 1.15f;
			return;
		}

		_dead         = true;
		_bouncingAway = true;

		SetDeferred(Area2D.PropertyName.Monitoring,  false);
		SetDeferred(Area2D.PropertyName.Monitorable, false);

		Vector2 backDir = _velocity.LengthSquared() > 1f
			? (-_velocity.Normalized())
			: new Vector2(-Direction, -0.5f).Normalized();
		_velocity = new Vector2(backDir.X * Mathf.Max(Speed * 0.55f, 180f), Mathf.Min(backDir.Y * 220f, -180f));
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
