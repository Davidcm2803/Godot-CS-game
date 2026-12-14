using Godot;

/// <summary>
/// Parte parcial de EnemyAI: detección del jugador por distancia real, no
/// por Area2D. Usa histéresis (AggroRange/DeaggroRange) para evitar
/// parpadeo de estado en el borde del rango, y AttackRange define qué tan
/// pegado debe estar para golpear.
/// </summary>
public partial class EnemyAI
{
	[ExportGroup("Detection")]
	// Rango en el que el enemigo "despierta" y empieza a perseguir
	[Export] public float AggroRange { get; set; } = 350f;
	// Rango en el que deja de perseguir — debe ser MAYOR a AggroRange para evitar parpadeo
	[Export] public float DeaggroRange { get; set; } = 450f;
	// Distancia de golpe: qué tan cerca debe estar del jugador para atacar
	[Export] public float AttackRange { get; set; } = 115f;

	// protected: EnemyRanged necesita leer _player y _playerInSight para
	// decidir cuándo mantener distancia en vez de cerrarla.
	protected bool   _playerInSight = false; // sabe dónde está el jugador, lo persigue
	protected bool   _playerInRange = false; // está lo bastante cerca para golpear
	protected Node2D _player        = null;

	// Se llama una vez desde _Ready del core para encontrar al jugador por grupo.
	protected void InitPlayerReference()
	{
		var candidates = GetTree().GetNodesInGroup("player");
		if (candidates.Count > 0)
			_player = candidates[0] as Node2D;

		if (_player == null)
			GD.PrintErr("[Enemy] No se encontró ningún nodo en el grupo 'player'.");
	}

	// Llamar cada physics frame, ANTES del switch de estados, desde _PhysicsProcess del core.
	// protected virtual por si algún tipo de enemigo necesita lógica extra
	// (ej. un rango mínimo además del máximo).
	protected virtual void UpdateDetection()
	{
		if (_player == null) return;

		// Radio real 2D para aggro/deaggro (persigue mientras el jugador esté dentro del radio)
		float distance = GlobalPosition.DistanceTo(_player.GlobalPosition);
		float distX    = Mathf.Abs(GlobalPosition.X - _player.GlobalPosition.X);
		float distY    = Mathf.Abs(GlobalPosition.Y - _player.GlobalPosition.Y);

		if (DebugLogs && Engine.GetPhysicsFrames() % 30 == 0)
			GD.Print($"[Detect] enemyPos={GlobalPosition} playerPos={_player.GlobalPosition} dist={distance:F1}");

		// Histéresis en la detección de largo alcance
		if (!_playerInSight && distance <= AggroRange)
			_playerInSight = true;
		else if (_playerInSight && distance > DeaggroRange)
			_playerInSight = false;

		// Rango de ataque cuerpo a cuerpo (cerca en X y a una altura alcanzable)
		bool wasInRange = _playerInRange;
		_playerInRange  = distX <= AttackRange && distY <= 90f;

		// Log solo cuando cambia el estado de rango, o cuando está persiguiendo
		// pero nunca llega a entrar en rango (sospecha de bloqueo físico).
		if (DebugLogs && (_playerInRange != wasInRange || (_playerInSight && !_playerInRange)))
			GD.Print($"[EnemyAI] distancia={distance:F1} AttackRange={AttackRange} inRange={_playerInRange} onFloor={IsOnFloor()} velX={Velocity.X:F1}");
	}
}
