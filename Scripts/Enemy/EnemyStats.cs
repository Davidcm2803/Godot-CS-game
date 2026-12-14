using Godot;

[GlobalClass]
public partial class EnemyStats : Resource
{
    [ExportGroup("Visual")]
    // Altura en píxeles que debe ocupar el sprite en pantalla, medido en la
    // animación de referencia (Attack). Poné acá el mismo valor que mide el
    // player en su Idle para que se vean del mismo porte.
    [Export] public float TargetHeightPixels { get; set; } = 80f;

    [ExportGroup("Vida")]
    [Export] public float MaxHealth { get; set; } = 100f;

    [ExportGroup("Movimiento")]
    [Export] public float PatrolSpeed { get; set; } = 60f;
    [Export] public float ChaseSpeed  { get; set; } = 140f;

    [ExportGroup("Detección")]
    [Export] public float AggroRange   { get; set; } = 350f;
    [Export] public float DeaggroRange { get; set; } = 450f;
    [Export] public float AttackRange  { get; set; } = 115f;

    [ExportGroup("Combate")]
    [Export] public float AttackDamage   { get; set; } = 10f;
    [Export] public float AttackCooldown { get; set; } = 0.8f;
    [Export] public float KnockbackForce { get; set; } = 180f;
}