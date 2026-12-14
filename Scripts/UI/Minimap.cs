using Godot;
using System.Collections.Generic;

/// <summary>
/// Minimap.cs
/// Minimapa en tiempo real arriba a la derecha del HUD.
/// Sigue al jugador en niveles anchos y dibuja el piso, plataformas,
/// checkpoints (rombo celeste), salidas (dorado), enemigos (rojo),
/// jefe (rojo-dorado) y al jugador (blanco-celeste).
/// </summary>
public partial class Minimap : Control
{
	private PlayerController _player;
	private readonly List<Rect2>  _platforms   = new();
	private readonly List<Node2D> _checkpoints = new();
	private readonly List<Node2D> _exits       = new();

	private float  _worldLeft  = 0f;
	private float  _worldRight = 1152f;
	private float  _floorY     = 611f;
	private float  _viewSpanX  = 1152f;
	private string _zoneTitle  = "";

	private Label _titleLabel;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		_titleLabel = GetNodeOrNull<Label>("ZoneLabel");
		CallDeferred(MethodName.ScanCurrentLevel);
	}

	private void ScanCurrentLevel()
	{
		_platforms.Clear();
		_checkpoints.Clear();
		_exits.Clear();

		var scene = GetTree()?.CurrentScene;
		if (scene == null) return;

		_zoneTitle = SceneTransition.GetZoneTitle(scene.SceneFilePath);
		if (_titleLabel != null)
			_titleLabel.Text = string.IsNullOrEmpty(_zoneTitle) ? scene.Name.ToString().ToUpper() : _zoneTitle;

		var players = GetTree().GetNodesInGroup("player");
		if (players.Count > 0)
			_player = players[0] as PlayerController;

		// Límites del nivel desde LevelCamera si existe, o desde Ground
		var cam = scene.FindChild("Camera2D", true, false);
		if (cam is LevelCamera lcam)
		{
			_worldLeft  = lcam.LevelLeftLimit;
			_worldRight = lcam.LevelRightLimit;
			_floorY     = lcam.FixedCameraY + 287f;
		}
		else if (_player != null)
		{
			_worldLeft  = _player.GlobalPosition.X - 400f;
			_worldRight = _player.GlobalPosition.X + 800f;
			_floorY     = _player.GlobalPosition.Y;

			// Ajusta con las paredes o Ground si existen
			var ground = scene.FindChild("Ground", true, false) as Node2D;
			if (ground != null)
			{
				var cs = ground.GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
				if (cs?.Shape is RectangleShape2D r)
				{
					float gx = cs.GlobalPosition.X;
					_worldLeft  = gx - r.Size.X * 0.5f;
					_worldRight = gx + r.Size.X * 0.5f;
					_floorY     = cs.GlobalPosition.Y - r.Size.Y * 0.5f;
				}
			}
		}

		// Plataformas saltables
		foreach (Node n in GetTree().GetNodesInGroup("platform"))
		{
			if (n is Node2D pNode)
			{
				var cs = pNode.GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
				if (cs?.Shape is RectangleShape2D r)
				{
					Vector2 c = cs.GlobalPosition;
					_platforms.Add(new Rect2(c.X - r.Size.X * 0.5f, c.Y - r.Size.Y * 0.5f, r.Size.X, r.Size.Y));
				}
			}
		}

		// Checkpoints y salidas
		CollectNodesRecursive(scene);
		QueueRedraw();
	}

	private void CollectNodesRecursive(Node node)
	{
		if (node is Checkpoint cp) _checkpoints.Add(cp);
		else if (node is LevelExit ex) _exits.Add(ex);

		foreach (Node child in node.GetChildren())
			CollectNodesRecursive(child);
	}

	public override void _Process(double delta)
	{
		QueueRedraw();
	}

	public override void _Draw()
	{
		float w = Size.X;
		float h = Size.Y;
		float topBar = 18f;
		float pad = 6f;

		// Fondo oscuro translúcido + borde carmesí fino
		DrawRect(new Rect2(0, 0, w, h), new Color(0.05f, 0.04f, 0.07f, 0.84f), true);
		DrawRect(new Rect2(0, 0, w, topBar), new Color(0.12f, 0.04f, 0.06f, 0.92f), true);
		DrawRect(new Rect2(0, 0, w, h), new Color(0.76f, 0.16f, 0.20f, 0.90f), false, 1.5f);

		float mapX0 = pad;
		float mapW  = w - pad * 2f;
		float mapY0 = topBar + pad;
		float mapH  = h - topBar - pad * 2f;

		// Ventana horizontal que sigue al jugador (o muestra toda la escena si es corta)
		float levelWidth = Mathf.Max(400f, _worldRight - _worldLeft);
		float spanX      = Mathf.Min(levelWidth, _viewSpanX * 1.15f);
		float camCenterX = _player != null && IsInstanceValid(_player)
			? _player.GlobalPosition.X
			: (_worldLeft + _worldRight) * 0.5f;

		float minX = Mathf.Clamp(camCenterX - spanX * 0.5f, _worldLeft, Mathf.Max(_worldLeft, _worldRight - spanX));
		float maxX = minX + spanX;

		float worldTopY = _floorY - 360f;
		float worldBotY = _floorY + 30f;

		Vector2 ToMap(Vector2 worldPos)
		{
			float nx = Mathf.InverseLerp(minX, maxX, worldPos.X);
			float ny = Mathf.InverseLerp(worldTopY, worldBotY, worldPos.Y);
			return new Vector2(
				mapX0 + Mathf.Clamp(nx, 0f, 1f) * mapW,
				mapY0 + Mathf.Clamp(ny, 0f, 1f) * mapH
			);
		}

		// 1) Línea del suelo
		float fy = ToMap(new Vector2(minX, _floorY)).Y;
		DrawLine(new Vector2(mapX0, fy), new Vector2(mapX0 + mapW, fy), new Color(0.55f, 0.52f, 0.58f, 0.9f), 2f);

		// 2) Plataformas
		foreach (var rect in _platforms)
		{
			if (rect.End.X < minX || rect.Position.X > maxX) continue;
			Vector2 p1 = ToMap(rect.Position);
			Vector2 p2 = ToMap(new Vector2(rect.End.X, rect.Position.Y));
			DrawLine(p1, p2, new Color(0.75f, 0.72f, 0.65f, 0.85f), 2.5f);
		}

		// 3) Salidas de nivel (marcadores dorados en bordes)
		foreach (var ex in _exits)
		{
			if (!IsInstanceValid(ex)) continue;
			if (ex.GlobalPosition.X < minX - 40f || ex.GlobalPosition.X > maxX + 40f) continue;
			Vector2 ep = ToMap(new Vector2(ex.GlobalPosition.X, _floorY - 50f));
			DrawRect(new Rect2(ep.X - 2f, ep.Y - 8f, 4f, 16f), new Color(0.95f, 0.78f, 0.28f, 0.85f), true);
		}

		// 4) Checkpoints (rombo celeste brillante)
		foreach (var cp in _checkpoints)
		{
			if (!IsInstanceValid(cp)) continue;
			if (cp.GlobalPosition.X < minX - 20f || cp.GlobalPosition.X > maxX + 20f) continue;
			Vector2 cpos = ToMap(cp.GlobalPosition + new Vector2(0f, -40f));
			var diamond = new Vector2[]
			{
				cpos + new Vector2(0, -5),
				cpos + new Vector2(4,  0),
				cpos + new Vector2(0,  5),
				cpos + new Vector2(-4, 0),
			};
			DrawColoredPolygon(diamond, new Color(0.35f, 0.96f, 0.95f, 1f));
		}

		// 5) Enemigos vivos (rojo) y Boss (carmesí con borde dorado)
		foreach (Node n in GetTree().GetNodesInGroup("enemy"))
		{
			if (n is not EnemyAI enemy || !IsInstanceValid(enemy)) continue;
			if (enemy.CurrentState == EnemyAI.State.Dead) continue;
			if (enemy.GlobalPosition.X < minX - 20f || enemy.GlobalPosition.X > maxX + 20f) continue;

			Vector2 epos = ToMap(enemy.GlobalPosition + new Vector2(0f, -35f));
			if (enemy is EnemyBoss)
			{
				DrawCircle(epos, 5.5f, new Color(0.98f, 0.78f, 0.25f, 1f));
				DrawCircle(epos, 4.0f, new Color(0.92f, 0.14f, 0.18f, 1f));
			}
			else
			{
				DrawCircle(epos, 3.0f, new Color(0.95f, 0.24f, 0.24f, 0.95f));
			}
		}

		// 6) Jugador (punto blanco-celeste brillante)
		if (_player != null && IsInstanceValid(_player))
		{
			Vector2 ppos = ToMap(_player.GlobalPosition + new Vector2(0f, -35f));
			DrawCircle(ppos, 5.0f, new Color(0.45f, 0.92f, 1.0f, 0.35f));
			DrawCircle(ppos, 3.2f, Colors.White);
		}
	}
}
