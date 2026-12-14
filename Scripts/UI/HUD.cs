using Godot;

public partial class HUD : Control
{
	private ProgressBar _healthBar;
	private ProgressBar _postureBar;
	private ProgressBar _enemyPostureBar;
	private Label       _parryLabel;
	private Label       _stunLabel;

	private float _parryLabelTimer = 0f;
	private float _stunLabelTimer  = 0f;
	private const float LabelDisplayTime = 0.6f;

	private PlayerController _player;
	private EnemyAI          _enemy;

	public override void _Ready()
	{
		// En HUD.tscn PlayerHealth/health_bar es un Sprite2D con HealthBar.cs,
		// por eso usamos GetNodeOrNull<ProgressBar> para no crashear con InvalidCastException.
		_healthBar       = GetNodeOrNull<ProgressBar>("PlayerHealth/health_bar");
		_postureBar      = GetNodeOrNull<ProgressBar>("PlayerPosture/posture_bar");
		_enemyPostureBar = GetNodeOrNull<ProgressBar>("EnemyPosture/enemy_posture_bar");
		_parryLabel      = GetNodeOrNull<Label>("ParryIndicator/Label")
						?? GetNodeOrNull<Label>("ParryIndicator");
		_stunLabel       = GetNodeOrNull<Label>("StunIndicator");

		if (_parryLabel != null)
		{
			_parryLabel.Text    = "PARRY!";
			_parryLabel.Visible = false;
		}
		if (_stunLabel != null) _stunLabel.Visible = false;

		if (_healthBar != null)
		{
			_healthBar.MaxValue = 100f;
			_healthBar.Value    = 100f;

			var redFill = new StyleBoxFlat { BgColor = new Color(0.85f, 0.1f, 0.1f) };
			var redBg   = new StyleBoxFlat { BgColor = new Color(0.2f, 0.0f, 0.0f) };
			_healthBar.AddThemeStyleboxOverride("fill", redFill);
			_healthBar.AddThemeStyleboxOverride("background", redBg);
		}

		if (_postureBar != null)
		{
			_postureBar.MaxValue = 100f;
			_postureBar.Value    = 0f;

			var postureFill = new StyleBoxFlat { BgColor = new Color(0.9f, 0.7f, 0.1f) };
			var postureBg   = new StyleBoxFlat { BgColor = new Color(0.2f, 0.15f, 0.0f) };
			_postureBar.AddThemeStyleboxOverride("fill", postureFill);
			_postureBar.AddThemeStyleboxOverride("background", postureBg);
		}

		if (_enemyPostureBar != null)
		{
			_enemyPostureBar.MaxValue = 100f;
			_enemyPostureBar.Value    = 0f;
		}

		CallDeferred(MethodName.ConnectToGameNodes);
	}

	private void ConnectToGameNodes()
	{
		var level = GetTree().CurrentScene;
		_player = level?.FindChild("Player", true, false) as PlayerController;
		_enemy  = level?.FindChild("Enemy",  true, false) as EnemyAI;

		if (_player != null)
		{
			if (_healthBar != null)
			{
				_player.Health.HealthChanged += OnPlayerHealthChanged;
				_healthBar.MaxValue = _player.Health.MaxHealth;
				_healthBar.Value    = _player.Health.CurrentHealth;
			}
			if (_postureBar != null)
			{
				_player.Posture.PostureChanged += OnPlayerPostureChanged;
				_postureBar.MaxValue = _player.Posture.MaxPosture;
				_postureBar.Value    = _player.Posture.CurrentPosture;
			}
		}

		if (_enemy != null)
		{
			_enemy.Posture.PostureChanged += OnEnemyPostureChanged;
			_enemy.Posture.PostureBroken  += OnEnemyPostureBroken;
		}
	}

	public override void _ExitTree()
	{
		if (_player != null)
		{
			if (_healthBar != null && _player.Health != null)
				_player.Health.HealthChanged -= OnPlayerHealthChanged;
			if (_postureBar != null && _player.Posture != null)
				_player.Posture.PostureChanged -= OnPlayerPostureChanged;
		}

		if (_enemy != null && _enemy.Posture != null)
		{
			_enemy.Posture.PostureChanged -= OnEnemyPostureChanged;
			_enemy.Posture.PostureBroken  -= OnEnemyPostureBroken;
		}
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;

		if (_parryLabelTimer > 0f)
		{
			_parryLabelTimer -= dt;
			if (_parryLabelTimer <= 0f && _parryLabel != null)
				_parryLabel.Visible = false;
		}

		if (_stunLabelTimer > 0f)
		{
			_stunLabelTimer -= dt;
			if (_stunLabelTimer <= 0f && _stunLabel != null)
				_stunLabel.Visible = false;
		}

		if (_player != null && _player.ParryWindowActive && _parryLabel != null && !_parryLabel.Visible)
		{
			_parryLabel.Visible = true;
			_parryLabelTimer    = LabelDisplayTime;
		}
	}

	private void OnPlayerHealthChanged(float current, float max)
	{
		if (_healthBar == null) return;
		_healthBar.MaxValue = max;
		_healthBar.Value    = current;
	}

	private void OnPlayerPostureChanged(float current, float max)
	{
		if (_postureBar == null) return;
		_postureBar.MaxValue = max;
		_postureBar.Value    = current;
	}

	private void OnEnemyPostureChanged(float current, float max)
	{
		if (_enemyPostureBar == null) return;
		_enemyPostureBar.MaxValue = max;
		_enemyPostureBar.Value    = current;
	}

	private void OnEnemyPostureBroken()
	{
		if (_stunLabel == null) return;
		_stunLabel.Text    = "POSTURE BROKEN!";
		_stunLabel.Visible = true;
		_stunLabelTimer    = 1.4f;
	}
}
