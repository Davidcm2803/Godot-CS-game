using Godot;

/// <summary>
/// PauseMenu.cs
/// Menú de pausa estilo indie activado con la acción "pause" (tecla Esc).
/// Debe tener ProcessMode = Always para responder mientras GetTree().Paused = true.
/// </summary>
public partial class PauseMenu : Control
{
	[Export] public string FirstLevelPath { get; set; } = "res://Scenes/Level/Level1_Valley.tscn";

	private Control       _mainPage;
	private Control       _controlsPage;
	private PanelContainer _card;
	private TextureButton _resumeBtn;
	private TextureButton _controlsBtn;
	private TextureButton _quitBtn;
	private TextureButton _restartBtn;
	private TextureButton _homeBtn;
	private TextureButton _audioBtn;
	private TextureButton _backBtn;

	private bool _isOpen = false;
	private bool _muted  = false;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		Visible     = false;

		_card         = GetNode<PanelContainer>("CenterContainer/Card");
		_mainPage     = GetNode<Control>("CenterContainer/Card/Margin/RootVBox/MainPage");
		_controlsPage = GetNode<Control>("CenterContainer/Card/Margin/RootVBox/ControlsPage");

		_resumeBtn   = GetNode<TextureButton>("CenterContainer/Card/Margin/RootVBox/MainPage/ResumeButton");
		_controlsBtn = GetNode<TextureButton>("CenterContainer/Card/Margin/RootVBox/MainPage/ControlsButton");
		_quitBtn     = GetNode<TextureButton>("CenterContainer/Card/Margin/RootVBox/MainPage/QuitButton");
		_restartBtn  = GetNode<TextureButton>("CenterContainer/Card/Margin/RootVBox/MainPage/QuickRow/RestartButton");
		_homeBtn     = GetNode<TextureButton>("CenterContainer/Card/Margin/RootVBox/MainPage/QuickRow/HomeButton");
		_audioBtn    = GetNode<TextureButton>("CenterContainer/Card/Margin/RootVBox/MainPage/QuickRow/AudioButton");
		_backBtn     = GetNode<TextureButton>("CenterContainer/Card/Margin/RootVBox/ControlsPage/BackButton");

		_resumeBtn.Pressed   += CloseMenu;
		_controlsBtn.Pressed += ShowControls;
		_backBtn.Pressed     += ShowMain;
		_restartBtn.Pressed  += RestartLevel;
		_homeBtn.Pressed     += ExitToMainMenu;
		_audioBtn.Pressed    += ToggleMute;
		_quitBtn.Pressed     += ExitToMainMenu;

		// Animación sutil de escala al pasar el mouse por encima
		foreach (var btn in new[] { _resumeBtn, _controlsBtn, _quitBtn, _restartBtn, _homeBtn, _audioBtn, _backBtn })
		{
			btn.PivotOffset = btn.CustomMinimumSize * 0.5f;
			btn.MouseEntered += () => AnimateHover(btn, 1.06f);
			btn.MouseExited  += () => AnimateHover(btn, 1.0f);
		}

		// Sincroniza estado inicial del bus de audio
		int masterBus = AudioServer.GetBusIndex("Master");
		if (masterBus >= 0)
			_muted = AudioServer.IsBusMute(masterBus);
		UpdateAudioVisual();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!@event.IsActionPressed("pause")) return;

		GetViewport().SetInputAsHandled();

		if (!_isOpen)
		{
			OpenMenu();
		}
		else if (_controlsPage.Visible)
		{
			ShowMain();
		}
		else
		{
			CloseMenu();
		}
	}

	public override void _ExitTree()
	{
		// Seguridad: nunca dejar el árbol pausado al cambiar de escena
		if (_isOpen && GetTree() != null)
			GetTree().Paused = false;
	}

	private void OpenMenu()
	{
		_isOpen = true;
		ShowMain();
		Visible = true;
		GetTree().Paused = true;

		// Fade + pop-in suave
		Modulate = new Color(1f, 1f, 1f, 0f);
		_card.PivotOffset = _card.Size * 0.5f;
		_card.Scale       = new Vector2(0.94f, 0.94f);

		var tween = CreateTween();
		tween.SetPauseMode(Tween.TweenPauseMode.Process);
		tween.SetParallel(true);
		tween.TweenProperty(this, "modulate:a", 1f, 0.14f);
		tween.TweenProperty(_card, "scale", Vector2.One, 0.16f)
			.SetTrans(Tween.TransitionType.Back)
			.SetEase(Tween.EaseType.Out);
	}

	private void CloseMenu()
	{
		_isOpen = false;
		Visible = false;
		GetTree().Paused = false;
	}

	private void ShowMain()
	{
		_mainPage.Visible     = true;
		_controlsPage.Visible = false;
	}

	private void ShowControls()
	{
		_mainPage.Visible     = false;
		_controlsPage.Visible = true;
	}

	private void RestartLevel()
	{
		CloseMenu();
		GetTree().CallDeferred(SceneTree.MethodName.ReloadCurrentScene);
	}

	private void ExitToMainMenu()
	{
		CloseMenu();
		if (SceneTransition.Instance != null)
			SceneTransition.Instance.ExitToMainMenu();
		else
			GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, SceneTransition.MainMenuScenePath);
	}

	private void ToggleMute()
	{
		int masterBus = AudioServer.GetBusIndex("Master");
		if (masterBus < 0) return;

		_muted = !_muted;
		AudioServer.SetBusMute(masterBus, _muted);
		UpdateAudioVisual();
	}

	private void UpdateAudioVisual()
	{
		if (_audioBtn == null) return;
		_audioBtn.Modulate    = _muted ? new Color(0.55f, 0.55f, 0.55f, 0.85f) : Colors.White;
		_audioBtn.TooltipText = _muted ? "Activar sonido" : "Silenciar sonido";
	}

	private void QuitGame()
	{
		ExitToMainMenu();
	}

	private void AnimateHover(Control target, float scale)
	{
		target.PivotOffset = target.Size * 0.5f;
		var tween = CreateTween();
		tween.SetPauseMode(Tween.TweenPauseMode.Process);
		tween.TweenProperty(target, "scale", new Vector2(scale, scale), 0.08f)
			.SetTrans(Tween.TransitionType.Quad)
			.SetEase(Tween.EaseType.Out);
	}
}
