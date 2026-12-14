using Godot;

/// <summary>
/// Enemigo jefe. Hereda toda la máquina de estados de EnemyAI tal cual.
/// Pensado para más adelante meterle fases según el % de vida (ej. a 50%
/// de vida cambia de patrón de ataque, se enoja y ataca más rápido, etc.)
///
/// ESQUELETO MÍNIMO: por ahora se comporta exactamente igual que un
/// enemigo normal, pero ya separado en su propia clase para no mezclar la
/// lógica de fases con el enemigo base cuando la agreguemos.
/// </summary>
public partial class EnemyBoss : EnemyAI
{
    [ExportGroup("Boss")]
    // % de vida (0 a 1) en el que arranca la fase 2. Se completa cuando
    // definamos el patrón de ataques del jefe en detalle.
    [Export] public float Phase2HealthPercent { get; set; } = 0.5f;

    protected bool _inPhase2 = false;

    // Punto de extensión para más adelante: EnemyAI ya conecta
    // HealthSystem.HealthChanged internamente (ver EnemyAI.cs). Cuando
    // definamos las fases, lo más limpio es sobreescribir ApplyStats() o
    // escuchar el propio Health.HealthChanged acá para chequear el umbral
    // y disparar la fase 2 (ej. subir ChaseSpeed, bajar AttackCooldown,
    // cambiar de patrón de ataque). Por ahora queda vacío a propósito.
}