using Godot;

/// <summary>
/// Projectile.cs
/// Viaja en linea recta, hace daño al primer Hurtbox enemigo que toca y se
/// destruye al chocar con el mundo (suelo/paredes) o al vencer su tiempo de vida.
///
/// Escena: Area2D (este script) + CollisionShape2D + AnimatedSprite2D, todos
/// CENTRADOS en el origen del Area2D (si no, la colision viaja separada del sprite).
/// CAPAS: layer 6 (PlayerHitbox), mask 1 (World) + 5 (EnemyHurtbox).
/// </summary>
public partial class Projectile : Area2D
{
	[Export] public float  Speed      { get; set; } = 400f;
	[Export] public float  Damage     { get; set; } = 15f;
	[Export] public float  PostureDmg { get; set; } = 10f;
	[Export] public float  Lifetime   { get; set; } = 3f;
	/// <summary>Bando que disparo el proyectil; golpea Hurtboxes con otro OwnerTag.</summary>
	[Export] public string OwnerTag   { get; set; } = "player";

	// Direccion de viaje: 1 = derecha, -1 = izquierda (la setea quien dispara)
	public float Direction { get; set; } = 1f;

	private float            _timer = 0f;
	private bool             _dead  = false;
	private AnimatedSprite2D _sprite;

	public override void _Ready()
	{
		_sprite = GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
		if (_sprite != null)
		{
			_sprite.FlipH = Direction < 0;
			_sprite.Play("Fly");
		}

		AreaEntered += OnAreaEntered;
		BodyEntered += OnBodyEntered;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_dead) return;
		float dt = (float)delta;

		Position += new Vector2(Direction * Speed * dt, 0f);

		_timer += dt;
		if (_timer >= Lifetime)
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
		if (body.IsInGroup(OwnerTag)) return; // ignora al dueño
		if (body.IsInGroup("platform")) return; // la onda atraviesa plataformas saltables
		Destroy();
	}

	private void Destroy()
	{
		if (_dead) return;
		_dead = true;

		SetDeferred(Area2D.PropertyName.Monitoring,  false);
		SetDeferred(Area2D.PropertyName.Monitorable, false);

		if (_sprite != null && _sprite.SpriteFrames != null && _sprite.SpriteFrames.HasAnimation("Hit"))
		{
			_sprite.Play("Hit");
			_sprite.AnimationFinished += QueueFree;
		}
		else
		{
			QueueFree();
		}
	}
}
