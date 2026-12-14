using Godot;

/// <summary>
/// Parte parcial de EnemyAI: animación, escala y orientación del sprite.
///
/// PROBLEMA: cada sprite sheet (Attack, Death, Hurt, Idle, Running) viene en
/// un canvas de tamaño distinto, Y con una cantidad distinta de espacio
/// transparente debajo de los pies del personaje. Escalar solo por el alto
/// del canvas (como antes) hace que el personaje "flote" o "se hunda" al
/// cambiar de animación, y ajustar un offset fijo a mano para una animación
/// no sirve para las demás porque el margen es distinto en cada una.
///
/// SOLUCIÓN: en vez de adivinar o ajustar a mano, el código lee los píxeles
/// reales del primer frame de cada animación (canal alpha) para encontrar
/// automáticamente la fila donde termina el personaje (sus pies) dentro del
/// canvas. Con eso:
///   1) Escala usando la altura REAL del personaje (no la del canvas) ->
///      todas las animaciones miden lo mismo de alto en pantalla.
///   2) Ancla los pies (Centered = false + Offset.Y calculado) a la misma
///      línea en TODAS las animaciones, sin importar cuánto aire tenga
///      cada canvas debajo del personaje.
///
/// REQUISITO DE IMPORT: para que Image.GetPixel() funcione, las texturas
/// (NightBorne_*.png) tienen que poder leerse desde CPU. En el import del
/// PNG (panel Importar), el "Compress > Mode" NO puede ser "VRAM Compressed"
/// (dejalo en "Lossless" o "Lossy"). Si no, la detección falla silenciosa y
/// cae al comportamiento anterior (usa el canvas completo, offset 0).
/// </summary>
public partial class EnemyAI
{
	[ExportGroup("Ajuste fino de animación")]
	// True si el sprite sheet viene dibujado mirando a la IZQUIERDA (ej. Demon Slime)
	[Export] public bool SpriteFacesLeftByDefault { get; set; } = false;
	// Altura objetivo en píxeles cuando el enemigo no tiene un EnemyStats asignado
	// (el jugador mide ~77px en Idle, así que 80px los deja parejos).
	[Export] public float DefaultTargetHeightPixels { get; set; } = 80f;
	// Corrección manual GLOBAL para plantar los pies exactamente sobre la superficie
	// del pasto/piedra (igual que el jugador en Y = +2). Positivo baja, negativo sube.
	[Export] public float GroundOffsetPixels { get; set; } = 2f;

	// BottomRow de cada frame de la animación "Death" para evitar que frames
	// posteriores (ej. explosión de NightBorne o caída del Bat) se hundan bajo el piso.
	protected int[] _deathFrameBottomRows;
	// termina el personaje (sus pies) en cada animación. Se calcula una
	// sola vez en ComputeAnimationScales() leyendo el canal alpha del PNG.
	protected System.Collections.Generic.Dictionary<string, int> _animContentBottomRow = new();

	// Alto REAL del personaje (sin el aire transparente) en cada animación,
	// también detectado automáticamente. Se usa para la escala en vez del
	// alto del canvas completo.
	protected System.Collections.Generic.Dictionary<string, int> _animContentHeight = new();

	// Centro horizontal de los pies y ancho del frame por animación, para que
	// el personaje quede siempre centrado en X = 0 (donde están las hitboxes).
	protected System.Collections.Generic.Dictionary<string, float> _animFeetCenterX = new();
	protected System.Collections.Generic.Dictionary<string, int>   _animFrameWidth  = new();

	// Reproduce la animación correspondiente al estado actual y corrige la
	// escala para que todas las animaciones se vean del mismo tamaño real.
	//
	// BUGFIX: antes State.Hurt y State.Stunned no tenían caso propio y caían
	// al "default => Idle", por eso nunca se veía la animación de daño.
	protected virtual void UpdateAnimation()
	{
		if (_sprite == null) return;

		string anim = _state switch
		{
			State.Attack                 => "Attack",
			State.Patrol or State.Chase  => IsMovingForAnimation() ? "Running" : "Idle",
			State.Evade                  => "Running",
			State.Dead                   => "Death",
			State.Hurt or State.Stunned  => "Hurt",
			_                            => "Idle"
		};

		if (_sprite.Animation != anim)
		{
			// IMPORTANTE en Godot 4: Play(anim) NO resetea Frame a 0 automáticamente al cambiar
			// de animación (solo recorta al máximo de la nueva). Resetear Frame=0 evita que
			// "Attack" arranque en el frame 5..11 heredado de Idle/Running y dispare el hitbox antes!
			_sprite.Frame         = 0;
			_sprite.FrameProgress = 0f;
			_sprite.Play(anim);
			if (_baseSpriteScale != Vector2.Zero)
				_sprite.Scale = _baseSpriteScale;
			UpdateSpriteFacing(anim);
		}
	}

	/// <summary>
	/// Fuerza el reinicio desde el frame 0 de una animación no cíclica (Attack, Hurt, Death),
	/// incluso si el sprite ya la tenía seleccionada.
	/// </summary>
	protected void RestartAnimationFromZero(string anim)
	{
		if (_sprite == null || _sprite.SpriteFrames == null || !_sprite.SpriteFrames.HasAnimation(anim))
			return;
		_sprite.Stop();
		_sprite.Animation     = anim;
		_sprite.Frame         = 0;
		_sprite.FrameProgress = 0f;
		_sprite.Play(anim);
		if (_baseSpriteScale != Vector2.Zero)
			_sprite.Scale = _baseSpriteScale;
		UpdateSpriteFacing(anim);
	}

	// Voltea el sprite según la dirección de movimiento, reubica las zonas
	// de golpe (hitbox/hurtbox), y ancla los pies del personaje a la misma
	// línea en pantalla sin importar la animación actual.
	protected virtual void UpdateSpriteFacing(string currentAnim = null)
	{
		if (_sprite == null) return;

		currentAnim ??= _sprite.Animation;

		bool flipH = SpriteFacesLeftByDefault ? (_facingDir > 0) : (_facingDir < 0);
		_sprite.FlipH    = flipH;
		_sprite.Centered = false; // necesario para poder anclar por los pies

		// Centra los pies del sprite en X = 0 (coincide con el CollisionShape2D
		// y el Hurtbox), teniendo en cuenta el espejado horizontal cuando FlipH=true.
		float offsetX = 0f;
		if (_animFeetCenterX.TryGetValue(currentAnim, out float centerX) &&
			_animFrameWidth.TryGetValue(currentAnim, out int frameW))
		{
			offsetX = flipH ? -(frameW - 1 - centerX) : -centerX;
		}

		float offsetY = GroundOffsetPixels;
		if (_animContentBottomRow.TryGetValue(currentAnim, out int bottomRow))
		{
			if (currentAnim == "Death" && _deathFrameBottomRows != null)
			{
				int fr = Mathf.Clamp(_sprite.Frame, 0, _deathFrameBottomRows.Length - 1);
				bottomRow = Mathf.Max(bottomRow, _deathFrameBottomRows[fr]);
			}
			offsetY -= (bottomRow + 1);
		}

		_sprite.Offset = new Vector2(offsetX, offsetY);

		_facingMirror.Apply(_facingDir);
	}

	// Calcula:
	//  1) _baseSpriteScale: factor uniforme para que la ALTURA REAL del
	//     personaje (no el canvas) en la animación de referencia (Attack)
	//     mida exactamente Stats.TargetHeightPixels en pantalla.
	//  2) _animScaleFactor: factor relativo por animación para que la altura
	//     REAL del personaje (detectada por píxel) sea igual en todas.
	//  3) _animContentBottomRow: fila donde terminan los pies en cada
	//     animación, usada por UpdateSpriteFacing() para el anclaje.
	protected virtual void ComputeAnimationScales()
	{
		var frames = _sprite.SpriteFrames;
		if (frames == null || !frames.HasAnimation(ReferenceAnimation)) return;

		_animContentBottomRow.Clear();
		_animContentHeight.Clear();
		_animFeetCenterX.Clear();
		_animFrameWidth.Clear();

		// Primero, medir el alto REAL del personaje en cada animación
		// (detección por píxel). Si falla para alguna, usamos el alto del
		// canvas completo como respaldo (comportamiento anterior).
		foreach (string anim in frames.GetAnimationNames())
		{
			var tex = frames.GetFrameTexture(anim, 0);
			int fallbackWidth  = tex.GetWidth();
			int fallbackHeight = tex.GetHeight();

			if (TryDetectContentBounds(tex, out int topRow, out int bottomRow, out float feetCenterX, out int frameW))
			{
				_animContentBottomRow[anim] = bottomRow;
				_animContentHeight[anim]    = (bottomRow - topRow + 1);
				_animFeetCenterX[anim]      = feetCenterX;
				_animFrameWidth[anim]       = frameW;
			}
			else
			{
				// No se pudo leer el PNG (probablemente compresión VRAM en
				// el import). Avisamos y usamos el canvas completo.
				GD.PrintErr($"[EnemyAnimator] No se pudo leer píxeles de la animación '{anim}' (revisá el import: Compress > Mode debe ser Lossless/Lossy, no VRAM Compressed). Usando el canvas completo como respaldo.");
				_animContentBottomRow[anim] = fallbackHeight - 1;
				_animContentHeight[anim]    = fallbackHeight;
				_animFeetCenterX[anim]      = fallbackWidth * 0.5f;
				_animFrameWidth[anim]       = fallbackWidth;
			}
		}

		// Cachea el bottomRow de cada frame de "Death" para que ningún frame se hunda bajo el piso
		if (frames.HasAnimation("Death"))
		{
			int cnt = frames.GetFrameCount("Death");
			_deathFrameBottomRows = new int[cnt];
			int fallback = _animContentBottomRow.TryGetValue("Death", out int f0) ? f0 : 0;
			for (int i = 0; i < cnt; i++)
			{
				var ftex = frames.GetFrameTexture("Death", i);
				_deathFrameBottomRows[i] = TryDetectContentBounds(ftex, out _, out int fbot, out _, out _)
					? fbot
					: fallback;
			}
		}

		if (!_animContentHeight.TryGetValue(ReferenceAnimation, out int referenceContentHeight) || referenceContentHeight <= 0)
			return;

		float targetHeight = (Stats != null) ? Stats.TargetHeightPixels : DefaultTargetHeightPixels;
		float uniformScale = targetHeight / referenceContentHeight;
		_baseSpriteScale   = new Vector2(uniformScale, uniformScale);

		// Aplica la escala inmediatamente (también durante StartDelay)
		_sprite.Scale = _baseSpriteScale;

		// Todas las animaciones usan factor 1.0 (misma escala de pixel art)
		_animScaleFactor.Clear();
		foreach (var kv in _animContentHeight)
			_animScaleFactor[kv.Key] = 1f;
	}

	// Lee el canal alpha del primer frame de una animación (a través de su
	// AtlasTexture) y devuelve la primera y última fila con algún píxel no
	// transparente, relativas al frame (0 = arriba del frame).
	// Devuelve false si no se pudo leer la textura (ej. VRAM compressed) o
	// si el frame está completamente transparente.
	private bool TryDetectContentBounds(Texture2D frameTexture, out int topRow, out int bottomRow, out float feetCenterX, out int frameWidth)
	{
		topRow      = 0;
		bottomRow   = 0;
		feetCenterX = 0f;
		frameWidth  = 0;

		if (frameTexture is not AtlasTexture atlasTex)
			return false;

		Texture2D atlasSource = atlasTex.Atlas;
		if (atlasSource == null)
			return false;

		Image img;
		try
		{
			img = atlasSource.GetImage();
		}
		catch
		{
			return false;
		}

		if (img == null)
			return false;

		if (img.IsCompressed())
		{
			if (img.Decompress() != Error.Ok)
				return false;
		}

		Rect2 region = atlasTex.Region;
		int rx = (int)region.Position.X;
		int ry = (int)region.Position.Y;
		int rw = (int)region.Size.X;
		int rh = (int)region.Size.Y;

		int imgW = img.GetWidth();
		int imgH = img.GetHeight();

		if (rw <= 0 || rh <= 0 || rx < 0 || ry < 0 || rx + rw > imgW || ry + rh > imgH)
			return false;

		const float alphaThreshold = 0.02f;

		int foundTop = -1;
		for (int y = 0; y < rh; y++)
		{
			for (int x = 0; x < rw; x++)
			{
				if (img.GetPixel(rx + x, ry + y).A > alphaThreshold)
				{
					foundTop = y;
					break;
				}
			}
			if (foundTop >= 0) break;
		}

		if (foundTop < 0)
			return false; // frame completamente transparente

		int foundBottom = -1;
		for (int y = rh - 1; y >= 0; y--)
		{
			for (int x = 0; x < rw; x++)
			{
				if (img.GetPixel(rx + x, ry + y).A > alphaThreshold)
				{
					foundBottom = y;
					break;
				}
			}
			if (foundBottom >= 0) break;
		}

		if (foundBottom < 0)
			return false;

		// Centro horizontal en la banda inferior (pies) para anclar el sprite en X = 0
		int band = Mathf.Max(4, (int)((foundBottom - foundTop + 1) * 0.15f));
		int minX = rw, maxX = -1;
		for (int y = Mathf.Max(foundTop, foundBottom - band); y <= foundBottom; y++)
		{
			for (int x = 0; x < rw; x++)
			{
				if (img.GetPixel(rx + x, ry + y).A > alphaThreshold)
				{
					if (x < minX) minX = x;
					if (x > maxX) maxX = x;
				}
			}
		}

		topRow      = foundTop;
		bottomRow   = foundBottom;
		feetCenterX = maxX >= minX ? (minX + maxX) * 0.5f : rw * 0.5f;
		frameWidth  = rw;
		return true;
	}
}
