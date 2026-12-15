using Godot;

/// <summary>
/// DeathMenu.cs
/// Pantalla de muerte estilo Souls/Sekiro.
/// Aparece al morir el jugador y permite reiniciar desde el último punto de guardado
/// (restaurando vida, pociones y enemigos) o salir del juego.
/// </summary>
public partial class DeathMenu : Control
{
	private Button           _respawnBtn;
	private TextureButton    _quitBtn;
	private PlayerController _player;
	private bool             _shown = false;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		Visible     = false;

		_respawnBtn = GetNode<Button>("CenterContainer/Card/Margin/VBox/RespawnButton");
		_quitBtn    = GetNode<TextureButton>("CenterContainer/Card/Margin/VBox/QuitButton");

		_respawnBtn.Pressed += OnRespawnPressed;
		_quitBtn.Pressed    += OnQuitPressed;

		CallDeferred(MethodName.BindPlayer);
	}

	private void BindPlayer()
	{
		var level = GetTree()?.CurrentScene;
		_player = level?.FindChild("Player", true, false) as PlayerController;
		if (_player?.Health != null)
			_player.Health.Died += OnPlayerDied;
	}

	public override void _ExitTree()
	{
		if (_player?.Health != null && IsInstanceValid(_player))
			_player.Health.Died -= OnPlayerDied;
	}

	private void OnPlayerDied()
	{
		if (_shown) return;
		_shown = true;

		// Espera breve para ver la animación de muerte antes de mostrar el menú
		var timer = GetTree().CreateTimer(0.85f);
		timer.Timeout += ShowDeathScreen;
	}

	private void ShowDeathScreen()
	{
		if (!IsInstanceValid(this)) return;
		Visible  = true;
		Modulate = new Color(1f, 1f, 1f, 0f);

		var tw = CreateTween();
		tw.SetPauseMode(Tween.TweenPauseMode.Process);
		tw.TweenProperty(this, "modulate:a", 1f, 0.35f);
	}

	private void OnRespawnPressed()
	{
		Visible = false;
		GetTree().Paused = false;
		SceneTransition.Instance?.RespawnPlayerAtCheckpoint();
	}

	private void OnQuitPressed()
	{
		Visible = false;
		GetTree().Paused = false;
		if (SceneTransition.Instance != null)
			SceneTransition.Instance.ExitToMainMenu();
		else
			GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, SceneTransition.MainMenuScenePath);
	}
}
