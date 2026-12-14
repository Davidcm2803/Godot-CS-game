using Godot;

/// <summary>
/// Enemigo jefe (Demon Slime). Hereda toda la máquina de estados de EnemyAI,
/// oculta la barra flotante individual (usa la barra fija superior central del HUD)
/// y activa Fase 2 al bajar del 50% de vida (más rápido y agresivo).
/// </summary>
public partial class EnemyBoss : EnemyAI
{
	[ExportGroup("Boss")]
	[Export] public string BossName            { get; set; } = "DEMON SLIME";
	[Export] public float  Phase2HealthPercent { get; set; } = 0.5f;

	protected bool _inPhase2 = false;

	public override void _Ready()
	{
		base._Ready();

		// El jefe usa la barra fija arriba en el centro del HUD, no la barrita flotante
		if (_healthBar != null)
			_healthBar.Visible = false;

		if (_health != null)
			_health.HealthChanged += CheckPhase2;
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

			// Pulso visual carmesí al entrar en Fase 2
			if (_sprite != null)
			{
				_sprite.Modulate = new Color(1.45f, 0.55f, 0.55f, 1f);
				var tw = CreateTween();
				tw.TweenProperty(_sprite, "modulate", new Color(1.12f, 0.90f, 0.90f, 1f), 0.5f);
			}
		}
	}
}
