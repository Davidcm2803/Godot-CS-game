using Godot;

/// <summary>
/// Enemigo volador. Hereda toda la máquina de estados de EnemyAI y solo
/// cambia lo necesario para que no caiga y pueda perseguir también en el
/// eje Y.
///
/// ESQUELETO MÍNIMO: el patrón de vuelo real (ondulación, si se posa a
/// descansar, etc.) se termina de definir cuando encaremos este tipo en
/// detalle. Por ahora: flota sin gravedad y persigue en X e Y dentro de un
/// rango de alturas.
/// </summary>
public partial class EnemyFlying : EnemyAI
{
    [ExportGroup("Flying")]
    // Altura mínima y máxima (en Y global) entre las que se mueve, para que
    // no vuele por encima de la cámara ni se meta bajo el piso.
    [Export] public float MinHeight { get; set; } = -400f;
    [Export] public float MaxHeight { get; set; } = -100f;

    // No aplica gravedad — el volador se mantiene en el aire siempre.
    protected override void ApplyGravity(float dt)
    {
        // Intencionalmente vacío: un volador no cae.
    }

    // Igual que StateChase de la base, pero también persigue en el eje Y
    // para acercarse/alejarse de la altura del jugador, dentro de los
    // límites MinHeight/MaxHeight.
    protected override void StateChase(float dt)
    {
        if (!_playerInSight)
        {
            ChangeState(State.Patrol);
            return;
        }

        _facingDir = (_player.GlobalPosition.X >= GlobalPosition.X) ? 1 : -1;
        UpdateSpriteFacing();

        if (_playerInRange)
        {
            Velocity = Vector2.Zero;
            if (_attackCdTimer <= 0f)
                ChangeState(State.PreAttack);
            return;
        }

        float dirX    = Mathf.Sign(_player.GlobalPosition.X - GlobalPosition.X);
        float targetY = Mathf.Clamp(_player.GlobalPosition.Y, MinHeight, MaxHeight);
        float dirY    = Mathf.Sign(targetY - GlobalPosition.Y);

        Velocity = new Vector2(ChaseSpeed * dirX, ChaseSpeed * dirY);
    }
}