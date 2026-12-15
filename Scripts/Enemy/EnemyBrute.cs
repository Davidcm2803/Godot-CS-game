using Godot;

/// <summary>
/// EnemyBrute.cs
/// Subclase POO de EnemyAI para enemigos pesados cuerpo a cuerpo (Guard y Elite).
/// - Velocidad más lenta al caminar y perseguir.
/// - Mayor vida y mucho más daño por golpe.
/// - Hiper-armadura (HasSuperArmor): sus golpes pesados no se interrumpen con
///   cortes normales, premiando hacerles Parry (Q) para paralizarlos.
/// </summary>
public partial class EnemyBrute : EnemyAI
{
	[ExportGroup("Brute (Pesado)")]
	[Export] public float HeavyStepSpeed { get; set; } = 70f;

	protected override bool HasSuperArmor => true;

	protected override void StateAttack(float dt)
	{
		// Paso pesado hacia adelante sincronizado con la ventana de impacto (frena si ya está a distancia de duelo)
		bool inStrike = (AttackHitStartFrame >= 0 && AttackHitEndFrame >= AttackHitStartFrame && _sprite != null)
			? (_sprite.Animation == "Attack" && _sprite.Frame >= Mathf.Max(0, AttackHitStartFrame - 1) && _sprite.Frame <= AttackHitEndFrame)
			: (_attackTimer >= AttackHitStart * 0.6f && _attackTimer < AttackHitEnd);
		bool tooClose = IsTutorialDummy || (_player != null && Mathf.Abs(_player.GlobalPosition.X - GlobalPosition.X) <= Mathf.Max(MinPlayerSpacingX, 74f));
		float vx = (inStrike && !tooClose) ? _facingDir * HeavyStepSpeed : Mathf.MoveToward(Velocity.X, 0f, 320f * dt);
		Velocity = new Vector2(vx, Velocity.Y);

		_attackTimer += dt;
		UpdateAttackHitboxWindow();

		if (_attackFinished || _attackTimer >= AttackDuration)
		{
			_attackTimer    = 0f;
			_attackFinished = false;
			_attackCdTimer  = AttackCooldown;
			_attackHitbox?.Deactivate();

			ChangeState(_playerInSight ? State.Chase : State.Patrol);
		}
	}
}
