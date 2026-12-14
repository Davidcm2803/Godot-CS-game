using Godot;

public partial class HUD : Control
{
	private Godot.Range _healthBar;
	private Godot.Range _postureBar;
	private Godot.Range _enemyPostureBar;
	private Label       _parryLabel;
	private Label       _stunLabel;

	// Poción de curación
	private Sprite2D    _potionIcon;
	private Label       _potionLabel;

	// Barra fija superior central del Boss (solo visible en escenas con EnemyBoss)
	private Control     _bossBarRoot;
	private Label       _bossNameLabel;
	private Godot.Range _bossHealthBar;
	private Label       _bossHpLabel;

	private float _parryLabelTimer = 0f;
	private float _stunLabelTimer  = 0f;
	private const float LabelDisplayTime = 0.6f;

	private PlayerController _player;
	private EnemyAI          _enemy;
	private EnemyBoss        _boss;

	public override void _Ready()
	{
		_healthBar       = GetNodeOrNull<Godot.Range>("PlayerHealth/health_bar");
		_postureBar      = GetNodeOrNull<Godot.Range>("PlayerPosture/posture_bar");
		_enemyPostureBar = GetNodeOrNull<Godot.Range>("EnemyPosture/enemy_posture_bar");
		_parryLabel      = GetNodeOrNull<Label>("ParryIndicator/Label")
						?? GetNodeOrNull<Label>("ParryIndicator");
		_stunLabel       = GetNodeOrNull<Label>("StunIndicator");

		_potionIcon    = GetNodeOrNull<Sprite2D>("PotionSlot/Icon");
		_potionLabel   = GetNodeOrNull<Label>("PotionSlot/CountLabel");

		_bossBarRoot   = GetNodeOrNull<Control>("BossBar");
		_bossNameLabel = GetNodeOrNull<Label>("BossBar/BossName");
		_bossHealthBar = GetNodeOrNull<Godot.Range>("BossBar/HealthBar");
		_bossHpLabel   = GetNodeOrNull<Label>("BossBar/HpLabel");

		if (_parryLabel != null)
		{
			_parryLabel.Text    = "PARRY!";
			_parryLabel.Visible = false;
		}
		if (_stunLabel   != null) _stunLabel.Visible   = false;
		if (_bossBarRoot != null) _bossBarRoot.Visible = false;

		if (_healthBar != null)
		{
			_healthBar.MaxValue = 100f;
			_healthBar.Value    = 100f;
			_healthBar.AddThemeStyleboxOverride("fill",       new StyleBoxFlat { BgColor = new Color(0.85f, 0.1f, 0.1f) });
			_healthBar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color(0.2f, 0.0f, 0.0f) });
		}

		if (_postureBar != null)
		{
			_postureBar.MaxValue = 100f;
			_postureBar.Value    = 0f;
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
			_player.PotionsChanged += OnPlayerPotionsChanged;
			_player.ParrySucceeded += OnPlayerParrySucceeded;
			OnPlayerPotionsChanged(_player.CurrentPotions, _player.MaxPotions);
		}

		if (_enemy != null)
		{
			_enemy.Posture.PostureChanged += OnEnemyPostureChanged;
			_enemy.Posture.PostureBroken  += OnEnemyPostureBroken;
		}

		// Busca si hay un Boss en la escena actual (por grupo "boss")
		var bosses = GetTree().GetNodesInGroup("boss");
		if (bosses.Count > 0 && bosses[0] is EnemyBoss boss && _bossBarRoot != null)
		{
			_boss = boss;
			_bossBarRoot.Visible = true;
			if (_bossNameLabel != null)
				_bossNameLabel.Text = _boss.BossName;

			_boss.Health.HealthChanged += OnBossHealthChanged;
			_boss.Health.Died          += OnBossDied;
			OnBossHealthChanged(_boss.Health.CurrentHealth, _boss.Health.MaxHealth);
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
			_player.PotionsChanged -= OnPlayerPotionsChanged;
			_player.ParrySucceeded -= OnPlayerParrySucceeded;
		}

		if (_enemy != null && _enemy.Posture != null)
		{
			_enemy.Posture.PostureChanged -= OnEnemyPostureChanged;
			_enemy.Posture.PostureBroken  -= OnEnemyPostureBroken;
		}

		if (_boss != null && _boss.Health != null)
		{
			_boss.Health.HealthChanged -= OnBossHealthChanged;
			_boss.Health.Died          -= OnBossDied;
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
	}

	private void OnPlayerParrySucceeded()
	{
		if (_parryLabel == null) return;
		_parryLabel.Text    = "PARRY!";
		_parryLabel.Visible = true;
		_parryLabelTimer    = LabelDisplayTime;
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

	private void OnPlayerPotionsChanged(int current, int max)
	{
		if (_potionLabel != null)
			_potionLabel.Text = current > 0 ? $"x{current} [F]" : "x0";
		if (_potionIcon != null)
			_potionIcon.Modulate = current > 0 ? Colors.White : new Color(0.45f, 0.45f, 0.45f, 0.6f);
	}

	private void OnBossHealthChanged(float current, float max)
	{
		if (_bossHealthBar != null)
		{
			_bossHealthBar.MaxValue = max;
			_bossHealthBar.Value    = current;
		}
		if (_bossHpLabel != null)
			_bossHpLabel.Text = $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
	}

	private void OnBossDied()
	{
		if (_bossHpLabel != null)
			_bossHpLabel.Text = "DERROTADO";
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
