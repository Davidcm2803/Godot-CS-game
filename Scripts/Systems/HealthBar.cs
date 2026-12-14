using Godot;

// Barra de vida visual. Sprite2D con Hframes configurado en el Inspector
// (tira horizontal, 7 frames: frame0=lleno, frame6=vacío). Escucha las
// señales de HealthSystem y cambia el frame mostrado.
public partial class HealthBar : Sprite2D
{
	// Referencia al HealthSystem del que escucha los cambios.
	// Si no se asigna a mano en el Inspector (por ejemplo porque el Hud vive
	// en una escena separada del Player), se busca por grupo en _Ready().
	[Export] public HealthSystem Health { get; set; }

	public override void _Ready()
	{
		if (Health == null)
		{
			var players = GetTree().GetNodesInGroup("player");
			if (players.Count > 0)
				Health = players[0].GetNodeOrNull<HealthSystem>("HealthSystem");
		}

		if (Health == null)
		{
			GD.PushError("HealthBar: no se encontró ningún HealthSystem (ni por Inspector ni por grupo 'player').");
			return;
		}

		Health.HealthChanged += OnHealthChanged;
		OnHealthChanged(Health.CurrentHealth, Health.MaxHealth);
	}

	// Calcula qué frame mostrar según el porcentaje de vida actual.
	private void OnHealthChanged(float current, float max)
	{
		float ratio = max > 0f ? current / max : 0f;
		ratio = Mathf.Clamp(ratio, 0f, 1f);

		// ratio=1 -> frame 0 (lleno) | ratio=0 -> frame Hframes-1 (vacío)
		int frameIndex = (int)Mathf.Round((1f - ratio) * (Hframes - 1));
		Frame = Mathf.Clamp(frameIndex, 0, Hframes - 1);
	}

	public override void _ExitTree()
	{
		if (Health != null)
			Health.HealthChanged -= OnHealthChanged;
	}
}
