using Godot;
using System.Collections.Generic;

/// <summary>
/// Hitbox.cs
/// Va en un Area2D que representa el golpe de un ataque.
/// Cuando se solapa con un Hurtbox del bando contrario entrega daño + daño de postura.
/// Arranca DESACTIVADO: el state machine lo activa solo durante los frames de golpe.
///
/// CAPAS DE FISICA (ver Project Settings > Layer Names > 2D Physics):
///   Hitbox del jugador : layer 6 (PlayerHitbox)  mask 5 (EnemyHurtbox)
///   Hitbox del enemigo : layer 7 (EnemyHitbox)   mask 4 (PlayerHurtbox)
/// Con eso un hitbox nunca "ve" su propio hurtbox ni los cuerpos fisicos.
///
/// Monitoring/Monitorable siempre se cambian con SetDeferred: Godot no deja
/// tocarlos dentro de una señal de fisica, y usando deferred en Activate Y en
/// Deactivate el orden se respeta (antes un Deactivate diferido podia apagar
/// un Activate que vino despues en el mismo frame).
/// </summary>
public partial class Hitbox : Area2D
{
	[Export] public float  Damage        { get; set; } = 20f;
	[Export] public float  PostureDamage { get; set; } = 18f;
	/// <summary>Bando del dueño para evitar self-hits ("player" o "enemy").</summary>
	[Export] public string OwnerTag      { get; set; } = "player";
	[Export] public bool   DebugLogs     { get; set; } = false;

	private bool _active = false;

	// Hurtboxes ya golpeados en esta activacion: un ataque = un golpe por objetivo
	private readonly HashSet<ulong> _alreadyHit = new();

	// Se dispara justo después de que un golpe conecta de verdad sobre un Hurtbox enemigo
	public event System.Action<Hurtbox> HitLanded;

	public bool IsActive => _active;

	public override void _Ready()
	{
		Monitoring  = false;
		Monitorable = false;
		AreaEntered += OnAreaEntered;
	}

	private void OnAreaEntered(Area2D area)
	{
		if (!_active) return;
		if (area is not Hurtbox hurtbox) return;
		if (hurtbox.OwnerTag == OwnerTag) return;

		ulong id = hurtbox.GetInstanceId();
		if (_alreadyHit.Contains(id)) return;
		_alreadyHit.Add(id);

		if (DebugLogs) GD.Print($"[Hitbox:{OwnerTag}] GOLPE a {hurtbox.GetParent()?.Name}");
		bool landed = hurtbox.ReceiveHit(Damage, PostureDamage, GlobalPosition, this);
		if (landed)
			HitLanded?.Invoke(hurtbox);
	}

	/// <summary>
	/// Activa el hitbox. Se puede llamar todos los frames de la ventana de
	/// ataque: solo la primera llamada hace algo.
	/// </summary>
	public void Activate()
	{
		if (_active) return;
		_active = true;
		_alreadyHit.Clear();

		if (DebugLogs) GD.Print($"[Hitbox:{OwnerTag}] Activate()");
		SetDeferred(Area2D.PropertyName.Monitoring,  true);
		SetDeferred(Area2D.PropertyName.Monitorable, true);
	}

	/// <summary>Desactiva el hitbox. Llamarlo varias veces no tiene costo.</summary>
	public void Deactivate()
	{
		if (!_active) return;
		_active = false;

		if (DebugLogs) GD.Print($"[Hitbox:{OwnerTag}] Deactivate()");
		SetDeferred(Area2D.PropertyName.Monitoring,  false);
		SetDeferred(Area2D.PropertyName.Monitorable, false);
	}

	/// <summary>Apagado definitivo al morir el dueño: deshabilita Monitoring, Monitorable y todos sus shapes.</summary>
	public void DisablePermanently()
	{
		_active = false;
		SetDeferred(Area2D.PropertyName.Monitoring,  false);
		SetDeferred(Area2D.PropertyName.Monitorable, false);
		foreach (Node child in GetChildren())
		{
			if (child is CollisionShape2D cs)
				cs.SetDeferred(CollisionShape2D.PropertyName.Disabled, true);
		}
	}
}
