using Godot;

// Área en el borde del mapa. Al entrar el jugador, carga la escena
// destino y lo posiciona en el spawn point indicado.
// Si LockWhileBossAlive = true, bloquea la salida mientras haya un Boss vivo en la escena.
public partial class LevelExit : Area2D
{
	[Export] public string TargetScenePath    { get; set; } = "";
	[Export] public string TargetSpawnPoint   { get; set; } = "SpawnLeft";
	[Export] public bool   LockWhileBossAlive { get; set; } = false;

	public override void _Ready()
	{
		BodyEntered += OnBodyEntered;
	}

	private void OnBodyEntered(Node2D body)
	{
		if (!body.IsInGroup("player")) return;
		if (string.IsNullOrEmpty(TargetScenePath)) return;

		if (LockWhileBossAlive && HasAliveBoss())
			return;

		SceneTransition.Instance.ChangeScene(TargetScenePath, TargetSpawnPoint);
	}

	private bool HasAliveBoss()
	{
		var bosses = GetTree().GetNodesInGroup("boss");
		foreach (Node node in bosses)
		{
			if (node is EnemyBoss boss && IsInstanceValid(boss) && boss.Health != null && !boss.Health.IsDead)
				return true;
		}
		return false;
	}
}
