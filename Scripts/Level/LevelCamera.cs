using Godot;

/// <summary>
/// LevelCamera.cs
/// Cámara 2D horizontal para niveles anchos con scroll y parallax.
/// Sigue al jugador en X respetando los límites del nivel y mantiene la altura Y
/// fija para que el piso quede siempre exactamente en el mismo píxel entre escenas.
/// </summary>
public partial class LevelCamera : Camera2D
{
	[Export] public int   LevelLeftLimit  { get; set; } = 0;
	[Export] public int   LevelRightLimit { get; set; } = 2304;
	[Export] public float FixedCameraY    { get; set; } = 324f;

	private Node2D _player;

	public override void _Ready()
	{
		LimitLeft   = LevelLeftLimit;
		LimitRight  = LevelRightLimit;
		LimitTop    = (int)(FixedCameraY - 324f);
		LimitBottom = (int)(FixedCameraY + 324f);

		PositionSmoothingEnabled = true;
		PositionSmoothingSpeed   = 7.0f;

		CallDeferred(MethodName.BindAndSnapToPlayer);
	}

	private void BindAndSnapToPlayer()
	{
		var players = GetTree().GetNodesInGroup("player");
		if (players.Count > 0)
			_player = players[0] as Node2D;

		if (_player != null)
		{
			GlobalPosition = new Vector2(_player.GlobalPosition.X, FixedCameraY);
			ResetSmoothing();
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_player == null || !IsInstanceValid(_player))
		{
			var players = GetTree().GetNodesInGroup("player");
			if (players.Count > 0)
				_player = players[0] as Node2D;
			return;
		}

		GlobalPosition = new Vector2(_player.GlobalPosition.X, FixedCameraY);
	}
}
