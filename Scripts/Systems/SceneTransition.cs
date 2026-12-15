using Godot;
using System.Collections.Generic;

/// <summary>
/// SceneTransition.cs (Autoload singleton)
/// Maneja:
///   1) Transiciones cinematográficas (Rojo oscuro -> Rojo-negro -> Negro -> Carga -> Fade out)
///      que funcionan tanto al descansar en un Checkpoint ("Descansando...") como de pantalla
///      de carga entre niveles y viaje rápido.
///   2) Persistencia estilo Souls/Sekiro (enemigos/bosses muertos, vida, pociones).
///   3) Registro de Checkpoints descubiertos para viaje rápido entre santuarios.
/// </summary>
public partial class SceneTransition : Node
{
	public sealed record CheckpointInfo(string DisplayName, string ScenePath, string NodeName);

	public static SceneTransition Instance { get; private set; }

	public string PendingSpawnPoint { get; private set; } = "";

	private readonly HashSet<string> _defeatedEnemies = new();
	private readonly List<CheckpointInfo> _discoveredCheckpoints = new();
	public IReadOnlyList<CheckpointInfo> DiscoveredCheckpoints => _discoveredCheckpoints;

	public bool  HasSavedPlayerState { get; private set; } = false;
	public float SavedHealth         { get; private set; } = 100f;
	public int   SavedPotions        { get; private set; } = 1;

	public string CheckpointScenePath { get; private set; } = "res://Scenes/Level/Level1_Valley.tscn";
	public string CheckpointNodeName  { get; private set; } = "CheckpointFlame";

	public bool IsTransitioning { get; private set; } = false;
	public string CurrentScenePath { get; private set; } = "";

	// Overlay global de transición / pantalla de carga (CanvasLayer 100)
	private CanvasLayer _overlayLayer;
	private ColorRect   _fadeRect;
	private Label       _statusLabel;

	private static readonly Dictionary<string, string> SceneDisplayNames = new()
	{
		{ "res://Scenes/Level/Level1_Valley.tscn",      "VALLE DE CASCADAS" },
		{ "res://Scenes/Level/Level2_Forest.tscn",      "BOSQUE DORADO" },
		{ "res://Scenes/Level/Level3_AutumnWoods.tscn", "BOSQUE EN OCASO" },
		{ "res://Scenes/Level/Level4_Canyon.tscn",      "CAÑÓN AL ATARDECER" },
		{ "res://Scenes/Level/Level5_MountainDusk.tscn","CORDILLERA CREPUSCULAR" },
		{ "res://Scenes/Level/Level6_Cemetery.tscn",    "CEMENTERIO NOCTURNO" },
		{ "res://Scenes/Level/Level7_BossArena.tscn",   "ARENA DEL DEMON SLIME" },
	};

	public override void _Ready()
	{
		Instance         = this;
		ProcessMode      = ProcessModeEnum.Always;
		CurrentScenePath = GetTree()?.CurrentScene?.SceneFilePath ?? "";

		// Checkpoint inicial disponible desde el arranque
		DiscoverCheckpoint("Valle de Cascadas", "res://Scenes/Level/Level1_Valley.tscn", "CheckpointFlame");

		BuildOverlayUI();
	}

	/// <summary>
	/// Devuelve la ruta res:// del nivel al que pertenece `node`.
	/// Funciona incluso durante _Ready() tras ChangeSceneToFile(), cuando
	/// GetTree().CurrentScene todavía es null en Godot 4.
	/// </summary>
	public static string GetLevelScenePath(Node node)
	{
		if (node == null) return Instance?.CurrentScenePath ?? "";

		if (node.Owner != null && !string.IsNullOrEmpty(node.Owner.SceneFilePath))
			return node.Owner.SceneFilePath;

		Window root = node.GetTree()?.Root;
		Node cursor = node;
		while (cursor != null && cursor.GetParent() != null && cursor.GetParent() != root)
			cursor = cursor.GetParent();
		if (cursor != null && !string.IsNullOrEmpty(cursor.SceneFilePath))
			return cursor.SceneFilePath;

		string cur = node.GetTree()?.CurrentScene?.SceneFilePath;
		if (!string.IsNullOrEmpty(cur)) return cur;

		return Instance?.CurrentScenePath ?? "";
	}

	private void BuildOverlayUI()
	{
		_overlayLayer = new CanvasLayer { Layer = 100, ProcessMode = ProcessModeEnum.Always };
		AddChild(_overlayLayer);

		_fadeRect = new ColorRect
		{
			Color       = new Color(0f, 0f, 0f, 0f),
			MouseFilter = Control.MouseFilterEnum.Ignore,
			Visible     = false
		};
		_fadeRect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_overlayLayer.AddChild(_fadeRect);

		_statusLabel = new Label
		{
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment   = VerticalAlignment.Center,
			MouseFilter         = Control.MouseFilterEnum.Ignore,
			Visible             = false
		};
		_statusLabel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_statusLabel.AddThemeFontSizeOverride("font_size", 28);
		_statusLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.88f, 0.82f, 1f));
		_overlayLayer.AddChild(_statusLabel);
	}

	public static string GetZoneTitle(string scenePath)
	{
		if (string.IsNullOrEmpty(scenePath)) return "";
		return SceneDisplayNames.TryGetValue(scenePath, out string title) ? title : "";
	}

	public void DiscoverCheckpoint(string displayName, string scenePath, string nodeName)
	{
		if (string.IsNullOrEmpty(scenePath) || string.IsNullOrEmpty(nodeName)) return;
		foreach (var cp in _discoveredCheckpoints)
		{
			if (cp.ScenePath == scenePath && cp.NodeName == nodeName)
				return;
		}
		_discoveredCheckpoints.Add(new CheckpointInfo(displayName, scenePath, nodeName));
	}

	/// <summary>Cambia de nivel directamente (sin pantalla de transición; la transición es solo para guardados).</summary>
	public void ChangeScene(string scenePath, string spawnPointName)
	{
		if (IsTransitioning) return;
		CurrentScenePath  = scenePath;
		PendingSpawnPoint = spawnPointName;
		GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, scenePath);
	}

	public string ConsumePendingSpawnPoint()
	{
		string spawn = PendingSpawnPoint;
		PendingSpawnPoint = "";
		return spawn;
	}

	// ─── Estado persistente de enemigos / bosses ────────────────────────────
	public void MarkEnemyDefeated(string enemyId)
	{
		if (!string.IsNullOrEmpty(enemyId))
			_defeatedEnemies.Add(enemyId);
	}

	public bool IsEnemyDefeated(string enemyId)
	{
		return !string.IsNullOrEmpty(enemyId) && _defeatedEnemies.Contains(enemyId);
	}

	public void RespawnAllEnemies()
	{
		_defeatedEnemies.Clear();
	}

	// ─── Estado persistente del jugador (HP + Pociones) ─────────────────────
	public void SavePlayerState(float currentHealth, int currentPotions)
	{
		HasSavedPlayerState = true;
		SavedHealth         = currentHealth;
		SavedPotions        = currentPotions;
	}

	/// <summary>
	/// Descansa en un checkpoint: transición rojo oscuro -> rojo-negro -> negro con
	/// "Descansando...", recarga vida/pociones, revive enemigos/bosses y recarga el nivel.
	/// </summary>
	public void RestAtCheckpoint(string displayName, string scenePath, string checkpointNodeName, float maxHealth, int maxPotions)
	{
		if (IsTransitioning) return;

		DiscoverCheckpoint(displayName, scenePath, checkpointNodeName);
		CheckpointScenePath = scenePath;
		CheckpointNodeName  = checkpointNodeName;
		HasSavedPlayerState = true;
		SavedHealth         = maxHealth;
		SavedPotions        = maxPotions;
		RespawnAllEnemies();

		PendingSpawnPoint = checkpointNodeName;
		RunTransition(scenePath, "Descansando...", isRest: true);
	}

	/// <summary>Viaje rápido a otro checkpoint descubierto.</summary>
	public void FastTravelTo(CheckpointInfo cp, float maxHealth, int maxPotions)
	{
		if (IsTransitioning || cp == null) return;

		CheckpointScenePath = cp.ScenePath;
		CheckpointNodeName  = cp.NodeName;
		HasSavedPlayerState = true;
		SavedHealth         = maxHealth;
		SavedPotions        = maxPotions;
		RespawnAllEnemies();

		PendingSpawnPoint = cp.NodeName;
		RunTransition(cp.ScenePath, $"Descansando...  {cp.DisplayName}", isRest: true);
	}

	/// <summary>Reaparece al jugador en el último checkpoint guardado al morir.</summary>
	public void RespawnPlayerAtCheckpoint()
	{
		if (IsTransitioning) return;

		HasSavedPlayerState = false;
		RespawnAllEnemies();
		PendingSpawnPoint = CheckpointNodeName;
		string target = string.IsNullOrEmpty(CheckpointScenePath)
			? "res://Scenes/Level/Level1_Valley.tscn"
			: CheckpointScenePath;
		RunTransition(target, "Descansando...", isRest: true);
	}

	/// <summary>
	/// Secuencia visual: transparente -> rojo oscuro -> rojo oscuro más negro -> negro total,
	/// recarga la escena en negro y vuelve suavemente al juego.
	/// </summary>
	private void RunTransition(string targetScenePath, string caption, bool isRest)
	{
		IsTransitioning       = true;
		_fadeRect.Visible     = true;
		_fadeRect.MouseFilter = Control.MouseFilterEnum.Stop;
		_fadeRect.Color       = new Color(0.30f, 0.02f, 0.04f, 0f);

		_statusLabel.Text     = caption;
		_statusLabel.Modulate = new Color(1f, 1f, 1f, 0f);
		_statusLabel.Visible  = true;

		float d1 = isRest ? 0.28f : 0.16f;
		float d2 = isRest ? 0.24f : 0.14f;
		float d3 = isRest ? 0.26f : 0.14f;
		float hold = isRest ? 0.30f : 0.14f;
		float fadeOut = isRest ? 0.38f : 0.24f;

		var tw = CreateTween();
		tw.SetPauseMode(Tween.TweenPauseMode.Process);

		// 1) Rojo oscuro
		tw.TweenProperty(_fadeRect, "color", new Color(0.34f, 0.03f, 0.05f, 0.90f), d1);
		// 2) Rojo oscuro más negro + aparece el texto
		tw.TweenProperty(_fadeRect, "color", new Color(0.12f, 0.01f, 0.02f, 0.98f), d2);
		tw.Parallel().TweenProperty(_statusLabel, "modulate:a", 1f, d2);
		// 3) Negro total
		tw.TweenProperty(_fadeRect, "color", new Color(0.01f, 0.01f, 0.02f, 1.0f), d3);

		// 4) Recarga / cambio de escena en negro
		tw.TweenCallback(Callable.From(() =>
		{
			CurrentScenePath = targetScenePath;
			GetTree().Paused = false;
			GetTree().ChangeSceneToFile(targetScenePath);
		}));

		// 5) Pausa breve en negro y regreso suave al juego
		tw.TweenInterval(hold);
		tw.TweenProperty(_statusLabel, "modulate:a", 0f, fadeOut * 0.6f);
		tw.Parallel().TweenProperty(_fadeRect, "color", new Color(0.01f, 0.01f, 0.02f, 0f), fadeOut);
		tw.TweenCallback(Callable.From(() =>
		{
			_fadeRect.Visible     = false;
			_fadeRect.MouseFilter = Control.MouseFilterEnum.Ignore;
			_statusLabel.Visible  = false;
			IsTransitioning       = false;
		}));
	}
}
