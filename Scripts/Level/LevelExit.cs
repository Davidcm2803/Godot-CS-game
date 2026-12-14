using Godot;

// Área en el borde del mapa. Al entrar el jugador, carga la escena
// destino y lo posiciona en el spawn point indicado.
// Si LockWhileBossAlive = true, bloquea la salida mientras haya un Boss vivo en la escena
// y la libera automáticamente al morir (incluso si el jugador ya estaba parado en el borde).
public partial class LevelExit : Area2D
{
	[Export] public string TargetScenePath    { get; set; } = "";
	[Export] public string TargetSpawnPoint   { get; set; } = "SpawnLeft";
	[Export] public bool   LockWhileBossAlive { get; set; } = false;

	private float _spawnGraceTimer   = 0.35f; // evita rebotar al entrar a una escena en el frame 1
	private bool  _playerInside      = false;
	private bool  _triggered         = false;

	public override void _Ready()
	{
		BodyEntered += OnBodyEntered;
		BodyExited  += OnBodyExited;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_triggered) return;

		if (_spawnGraceTimer > 0f)
		{
			_spawnGraceTimer -= (float)delta;
			return;
		}

		// Si el jugador ya estaba dentro de una salida bloqueada por Boss,
		// dispara el cambio de escena apenas muera el Boss.
		if (_playerInside)
			TryTriggerExit();
	}

	private void OnBodyEntered(Node2D body)
	{
		if (!body.IsInGroup("player")) return;
		_playerInside = true;
		if (_spawnGraceTimer <= 0f)
			TryTriggerExit();
	}

	private void OnBodyExited(Node2D body)
	{
		if (!body.IsInGroup("player")) return;
		_playerInside = false;
	}

	private void TryTriggerExit()
	{
		if (_triggered || string.IsNullOrEmpty(TargetScenePath)) return;
		if (LockWhileBossAlive && HasAliveBoss()) return;

		_triggered = true;
		SceneTransition.Instance?.ChangeScene(TargetScenePath, TargetSpawnPoint);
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
