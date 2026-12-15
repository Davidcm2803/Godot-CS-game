using Godot;

/// <summary>
/// MainMenu.cs
/// Menú principal estilo indie pixel-art de One Thunder.
/// Permite:
///   - Continuar partida (si existe user://save.json) reapareciendo en el último checkpoint.
///   - Crear nueva partida (con confirmación si ya existe un guardado previo).
///   - Consultar controles y silenciar audio.
///   - Salir del juego (oculto automáticamente en WebAssembly donde el navegador controla la pestaña).
/// </summary>
public partial class MainMenu : Control
{
	private Control       _mainPage;
	private Control       _controlsPage;
	private Control       _confirmNewGamePage;
	private Button        _continueBtn;
	private Button        _newGameBtn;
	private Button        _controlsBtn;
	private Button        _quitBtn;
	private Button        _backBtn;
	private Button        _confirmYesBtn;
	private Button        _confirmCancelBtn;
	private Label         _saveInfoLabel;
	private TextureButton _audioBtn;
	private PanelContainer _card;

	private bool _muted = false;

	public override void _Ready()
	{
		ProcessMode      = ProcessModeEnum.Always;
		GetTree().Paused = false;

		_card               = GetNode<PanelContainer>("CenterContainer/Card");
		_mainPage           = GetNode<Control>("CenterContainer/Card/Margin/RootVBox/MainPage");
		_controlsPage       = GetNode<Control>("CenterContainer/Card/Margin/RootVBox/ControlsPage");
		_confirmNewGamePage = GetNode<Control>("CenterContainer/Card/Margin/RootVBox/ConfirmNewGamePage");

		_continueBtn      = GetNode<Button>("CenterContainer/Card/Margin/RootVBox/MainPage/ContinueButton");
		_newGameBtn       = GetNode<Button>("CenterContainer/Card/Margin/RootVBox/MainPage/NewGameButton");
		_controlsBtn      = GetNode<Button>("CenterContainer/Card/Margin/RootVBox/MainPage/ControlsButton");
		_quitBtn          = GetNode<Button>("CenterContainer/Card/Margin/RootVBox/MainPage/QuitButton");
		_saveInfoLabel    = GetNode<Label>("CenterContainer/Card/Margin/RootVBox/MainPage/SaveInfoLabel");
		_backBtn          = GetNode<Button>("CenterContainer/Card/Margin/RootVBox/ControlsPage/BackButton");
		_confirmYesBtn    = GetNode<Button>("CenterContainer/Card/Margin/RootVBox/ConfirmNewGamePage/ConfirmRow/ConfirmYesButton");
		_confirmCancelBtn = GetNode<Button>("CenterContainer/Card/Margin/RootVBox/ConfirmNewGamePage/ConfirmRow/ConfirmCancelButton");
		_audioBtn         = GetNode<TextureButton>("AudioButton");

		_continueBtn.Pressed      += OnContinuePressed;
		_newGameBtn.Pressed       += OnNewGamePressed;
		_controlsBtn.Pressed      += ShowControls;
		_quitBtn.Pressed          += OnQuitPressed;
		_backBtn.Pressed          += ShowMain;
		_confirmYesBtn.Pressed    += OnConfirmNewGame;
		_confirmCancelBtn.Pressed += ShowMain;
		_audioBtn.Pressed         += ToggleMute;

		// En navegador (WebAssembly) no se puede cerrar la pestaña con GetTree().Quit()
		if (OS.HasFeature("web"))
			_quitBtn.Visible = false;

		int masterBus = AudioServer.GetBusIndex("Master");
		if (masterBus >= 0)
			_muted = AudioServer.IsBusMute(masterBus);
		UpdateAudioVisual();

		RefreshSaveState();
		ShowMain();
		PlayIntroAnimation();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!@event.IsActionPressed("pause")) return;
		if (_controlsPage.Visible || _confirmNewGamePage.Visible)
		{
			GetViewport().SetInputAsHandled();
			ShowMain();
		}
	}

	private void RefreshSaveState()
	{
		bool hasSave = SceneTransition.Instance != null && SceneTransition.Instance.HasSaveFile;
		if (hasSave)
			hasSave = SceneTransition.Instance.LoadProgress();

		_continueBtn.Visible = hasSave;

		if (hasSave)
		{
			string zone = SceneTransition.Instance.SavedZoneDisplayName;
			_saveInfoLabel.Text    = $"Último punto de control: {zone}";
			_saveInfoLabel.Visible = true;
			_continueBtn.GrabFocus();
		}
		else
		{
			_saveInfoLabel.Visible = false;
			_newGameBtn.GrabFocus();
		}
	}

	private void PlayIntroAnimation()
	{
		_card.Modulate = new Color(1f, 1f, 1f, 0f);
		var tw = CreateTween();
		tw.TweenProperty(_card, "modulate:a", 1f, 0.35f)
			.SetTrans(Tween.TransitionType.Quad)
			.SetEase(Tween.EaseType.Out);
	}

	private void ShowMain()
	{
		_mainPage.Visible           = true;
		_controlsPage.Visible       = false;
		_confirmNewGamePage.Visible = false;
	}

	private void ShowControls()
	{
		_mainPage.Visible           = false;
		_controlsPage.Visible       = true;
		_confirmNewGamePage.Visible = false;
	}

	private void ShowConfirmNewGame()
	{
		_mainPage.Visible           = false;
		_controlsPage.Visible       = false;
		_confirmNewGamePage.Visible = true;
		_confirmCancelBtn.GrabFocus();
	}

	private void OnContinuePressed()
	{
		if (SceneTransition.Instance == null) return;
		if (!SceneTransition.Instance.ContinueSavedGame())
			RefreshSaveState();
	}

	private void OnNewGamePressed()
	{
		if (SceneTransition.Instance != null && SceneTransition.Instance.HasSaveFile)
		{
			ShowConfirmNewGame();
			return;
		}
		SceneTransition.Instance?.StartNewGame();
	}

	private void OnConfirmNewGame()
	{
		SceneTransition.Instance?.StartNewGame();
	}

	private void OnQuitPressed()
	{
		GetTree().Quit();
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
}
