using Godot;
using System.Collections.Generic;

/// <summary>
/// FacingMirror.cs
/// Espeja horizontalmente nodos hijos (CollisionShape2D de hitboxes/hurtboxes,
/// Marker2D de spawn, etc.) segun hacia donde mira el personaje.
///
/// REGLA: en el editor arma todo MIRANDO A LA DERECHA. Al arrancar se guarda
/// la posicion original de cada nodo y cuando el personaje mira a la izquierda
/// se usa X = -X original. Asi el hitbox siempre queda delante del personaje
/// y nunca "se queda pegado" del lado equivocado.
/// </summary>
public sealed class FacingMirror
{
	private readonly List<(Node2D node, Vector2 basePos)> _entries = new();
	private int _lastDir = 0;

	/// <summary>Registra un nodo suelto (por ejemplo un Marker2D).</summary>
	public void Track(Node2D node)
	{
		if (node == null) return;
		_entries.Add((node, node.Position));
	}

	/// <summary>Registra todas las CollisionShape2D / CollisionPolygon2D hijas de un Area2D.</summary>
	public void TrackShapesOf(Node parent)
	{
		if (parent == null) return;
		foreach (Node child in parent.GetChildren())
		{
			if (child is CollisionShape2D || child is CollisionPolygon2D)
				Track((Node2D)child);
		}
	}

	/// <summary>Aplica la direccion: 1 = derecha (posicion original), -1 = izquierda (espejado).</summary>
	public void Apply(int facingDir, bool force = false)
	{
		int dir = facingDir < 0 ? -1 : 1;
		if (!force && dir == _lastDir) return;
		_lastDir = dir;

		foreach (var (node, basePos) in _entries)
		{
			if (!GodotObject.IsInstanceValid(node)) continue;
			node.Position = new Vector2(basePos.X * dir, basePos.Y);

			// Los poligonos no son simetricos: hay que invertirlos tambien
			if (node is CollisionPolygon2D)
				node.Scale = new Vector2(Mathf.Abs(node.Scale.X) * dir, node.Scale.Y);
		}
	}
}
