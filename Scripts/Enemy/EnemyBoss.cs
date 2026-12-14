using Godot;

/// <summary>
/// Enemigo jefe (Demon Slime). Hereda EnemyAI, oculta la barra flotante individual
/// (usa la barra fija superior central del HUD), resiste un poco más la parálisis de
/// parry y activa Fase 2 al bajar del 50% de vida.
/// </summary>
public partial class EnemyBoss : EnemyAI
{
	[ExportGroup("Boss")]
	[Export] public string BossName            { get; set; } = "DEMON SLIME";
	[Export] public float  Phase2HealthPercent { get; set; } = 0.5f;

	protected bool _inPhase2 = false;

	// El jefe gigante tiene hiper-armadura durante sus ataques: golpes ligeros no lo interrumpen
	// ni reinician su animación; para frenarlo hay que hacerle Parry (Q) o romper su postura.
	protected override bool HasSuperArmor => true;

	// Los jefes son inmunes al jalón/cambio de lado del ataque con clic derecho
	public override bool CanBePulled => false;

	protected override Color BaseSpriteTint =>
		_inPhase2 ? new Color(1.12f, 0.90f, 0.90f, 1f) : Colors.White;

	public override void _Ready()
	{
		base._Ready();

		if (_healthBar != null)
			_healthBar.Visible = false;

		if (_health != null)
			_health.HealthChanged += CheckPhase2;
	}

	public override void OnParried(float postureDamage, float stunDuration, Vector2 parryOrigin)
	{
		// El jefe también queda paralizado al hacerle parry, pero un poco menos que un enemigo común
		base.OnParried(postureDamage, stunDuration * 0.72f, parryOrigin);
	}

	protected override void OnEnterState(State next)
	{
		base.OnEnterState(next);
		if (next == State.PreAttack && _sprite != null)
			_sprite.Modulate = new Color(1.30f, 0.92f, 0.78f, 1f);
	}

	protected override void OnExitState(State prev)
	{
		base.OnExitState(prev);
		if (prev == State.PreAttack && _sprite != null)
			_sprite.Modulate = BaseSpriteTint;
	}

	private void CheckPhase2(float current, float max)
	{
		if (_inPhase2 || max <= 0f || current <= 0f) return;
		if (current / max <= Phase2HealthPercent)
		{
			_inPhase2       = true;
			ChaseSpeed     *= 1.30f;
			AttackCooldown *= 0.65f;
			AttackDamage   *= 1.20f;

			if (_sprite != null)
			{
				_sprite.Modulate = new Color(1.45f, 0.55f, 0.55f, 1f);
				var tw = CreateTween();
				tw.TweenProperty(_sprite, "modulate", BaseSpriteTint, 0.5f);
			}
		}
	}
}
