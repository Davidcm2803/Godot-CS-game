using Godot;

/// <summary>
/// Checkpoint.cs
/// Santuario de guardado estilo Souls/Sekiro.
/// - Al acercarte muestra "[Clic Izq.] Descansar" (y "[V] Viajar" si hay >=2 santuarios descubiertos).
/// - Clic Izquierdo: ejecuta la transición rojo oscuro -> negro con "Descansando...",
///   recarga vida + pociones y revive enemigos/bosses.
/// - Tecla V: abre el menú de viaje rápido para moverte entre checkpoints descubiertos.
/// </summary>
public partial class Checkpoint : Area2D
{
	[Export] public string CheckpointDisplayName { get; set; } = "Valle de Cascadas";

	private AnimatedSprite2D _sprite;
	private Label            _promptLabel;

	private PlayerController _playerInside = null;
	private bool             _resting      = false;

	// Menú de viaje rápido entre checkpoints (CanvasLayer dinámico)
	private CanvasLayer    _travelLayer;
	private Control        _travelRoot;
	private VBoxContainer  _travelList;
	private bool           _travelOpen = false;

	public override void _Ready()
	{
		_sprite      = GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
		_promptLabel = GetNodeOrNull<Label>("PromptLabel");

		_sprite?.Play("Idle");
		if (_promptLabel != null) _promptLabel.Visible = false;

		BodyEntered += OnBodyEntered;
		BodyExited  += OnBodyExited;

		// Registra este checkpoint en el singleton de viaje rápido (funciona también durante ChangeSceneToFile)
		string scenePath = SceneTransition.GetLevelScenePath(this);
		if (!string.IsNullOrEmpty(scenePath))
			SceneTransition.Instance?.DiscoverCheckpoint(CheckpointDisplayName, scenePath, Name);

		BuildTravelUI();
	}

	private void BuildTravelUI()
	{
		_travelLayer = new CanvasLayer { Layer = 20, ProcessMode = ProcessModeEnum.Always };
		AddChild(_travelLayer);

		_travelRoot = new Control { Visible = false };
		_travelRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_travelLayer.AddChild(_travelRoot);

		var bg = new ColorRect { Color = new Color(0.03f, 0.01f, 0.02f, 0.78f) };
		bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_travelRoot.AddChild(bg);

		var center = new CenterContainer();
		center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_travelRoot.AddChild(center);

		var card = new PanelContainer { CustomMinimumSize = new Vector2(360, 0) };
		card.AddThemeStyleboxOverride("panel", new StyleBoxFlat
		{
			BgColor = new Color(0.06f, 0.05f, 0.07f, 0.96f),
			BorderColor = new Color(0.76f, 0.14f, 0.18f, 0.95f),
			BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
			CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8,
			CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8,
		});
		center.AddChild(card);

		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_left", 24);
		margin.AddThemeConstantOverride("margin_right", 24);
		margin.AddThemeConstantOverride("margin_top", 20);
		margin.AddThemeConstantOverride("margin_bottom", 20);
		card.AddChild(margin);

		var vbox = new VBoxContainer();
		vbox.AddThemeConstantOverride("separation", 10);
		margin.AddChild(vbox);

		var title = new Label
		{
			Text = "VIAJE RÁPIDO",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		title.AddThemeFontSizeOverride("font_size", 22);
		title.AddThemeColorOverride("font_color", new Color(0.96f, 0.88f, 0.72f));
		vbox.AddChild(title);

		_travelList = new VBoxContainer();
		_travelList.AddThemeConstantOverride("separation", 8);
		vbox.AddChild(_travelList);

		var closeBtn = new Button { Text = "CERRAR [V / ESC]", CustomMinimumSize = new Vector2(0, 38) };
		closeBtn.Pressed += CloseTravelMenu;
		vbox.AddChild(closeBtn);
	}

	public override void _Process(double delta)
	{
		if (_travelOpen)
		{
			if (Input.IsKeyPressed(Key.Escape))
				CloseTravelMenu();
			return;
		}

		if (_resting || _playerInside == null) return;
		if (SceneTransition.Instance != null && SceneTransition.Instance.IsTransitioning) return;
		if (_playerInside.CurrentState == PlayerController.State.Dead) return;

		if (Input.IsActionJustPressed("attack"))
		{
			_resting = true;
			_playerInside.IsNearCheckpoint = false;

			string scenePath = SceneTransition.GetLevelScenePath(this);
			SceneTransition.Instance?.RestAtCheckpoint(
				CheckpointDisplayName,
				scenePath,
				Name,
				_playerInside.Health.MaxHealth,
				_playerInside.MaxPotions
			);
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (_playerInside == null) return;
		if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.V)
		{
			GetViewport().SetInputAsHandled();
			if (_travelOpen) CloseTravelMenu();
			else OpenTravelMenu();
		}
	}

	private void OpenTravelMenu()
	{
		if (SceneTransition.Instance == null) return;
		_travelOpen = true;
		_travelRoot.Visible = true;
		GetTree().Paused = true;

		foreach (Node child in _travelList.GetChildren())
			child.QueueFree();

		foreach (var cp in SceneTransition.Instance.DiscoveredCheckpoints)
		{
			var target = cp;
			var btn = new Button
			{
				Text = target.DisplayName,
				CustomMinimumSize = new Vector2(280, 42)
			};
			btn.Pressed += () =>
			{
				CloseTravelMenu();
				if (_playerInside != null)
				{
					_resting = true;
					SceneTransition.Instance?.FastTravelTo(target, _playerInside.Health.MaxHealth, _playerInside.MaxPotions);
				}
			};
			_travelList.AddChild(btn);
		}
	}

	private void CloseTravelMenu()
	{
		_travelOpen = false;
		if (_travelRoot != null) _travelRoot.Visible = false;
		if (GetTree() != null) GetTree().Paused = false;
	}

	private void OnBodyEntered(Node2D body)
	{
		if (body is not PlayerController player) return;
		_playerInside = player;
		_playerInside.IsNearCheckpoint = true;
		if (_promptLabel != null)
		{
			bool canTravel = SceneTransition.Instance != null && SceneTransition.Instance.DiscoveredCheckpoints.Count > 1;
			_promptLabel.Text    = canTravel ? "[Clic Izq.] Descansando  |  [V] Viajar" : "[Clic Izq.] Descansando";
			_promptLabel.Visible = true;
		}
	}

	private void OnBodyExited(Node2D body)
	{
		if (body != _playerInside) return;
		_playerInside.IsNearCheckpoint = false;
		_playerInside = null;
		if (_promptLabel != null) _promptLabel.Visible = false;
	}

	public override void _ExitTree()
	{
		if (_travelOpen && GetTree() != null)
			GetTree().Paused = false;
		if (_playerInside != null && IsInstanceValid(_playerInside))
			_playerInside.IsNearCheckpoint = false;
	}
}
