using Godot;

/// <summary>
/// Enemigo a distancia (mago / arquero). Hereda toda la máquina de estados
/// de EnemyAI, pero en vez de cerrar distancia y golpear cuerpo a cuerpo,
/// mantiene una distancia ideal respecto al jugador y dispara un proyectil.
///
/// ESQUELETO MÍNIMO — falta definir con vos: qué escena de proyectil usa,
/// si tiene tiempo de "canalización" antes de disparar, cadencia de disparo,
/// si el proyectil sigue al jugador o va en línea recta, etc. Eso lo
/// terminamos cuando encaremos este tipo puntualmente.
/// </summary>
public partial class EnemyRanged : EnemyAI
{
    [ExportGroup("Ranged")]
    // Escena del proyectil a instanciar al atacar (asignar en el editor)
    [Export] public PackedScene ProjectileScene { get; set; }
    // Distancia mínima que intenta mantener respecto al jugador — si el
    // jugador se acerca demasiado, retrocede en vez de quedarse quieto.
    [Export] public float MinDistance { get; set; } = 80f;

    protected bool _hasFiredThisAttack = false;

    // En vez de cerrar distancia, se mantiene entre MinDistance y AttackRange.
    // Si el jugador está muy cerca, retrocede; si está en rango, dispara.
    protected override void StateChase(float dt)
    {
        if (_player == null || !_playerInSight)
        {
            ChangeState(State.Patrol);
            return;
        }

        float dx = _player.GlobalPosition.X - GlobalPosition.X;
        float distance = Mathf.Abs(dx);
        SetFacingToward(_player.GlobalPosition.X);

        if (distance < MinDistance)
        {
            // Demasiado cerca: retrocede
            Velocity = new Vector2(-ChaseSpeed * _facingDir, Velocity.Y);
        }
        else if (_playerInRange)
        {
            Velocity = new Vector2(0f, Velocity.Y);
            if (_attackCdTimer <= 0f)
                ChangeState(State.PreAttack);
        }
        else
        {
            Velocity = new Vector2(ChaseSpeed * _facingDir, Velocity.Y);
        }
    }

    protected override void OnEnterState(State next)
    {
        base.OnEnterState(next);
        if (next == State.Attack)
            _hasFiredThisAttack = false;
    }

    // En vez de activar un Hitbox cuerpo a cuerpo, instancia un proyectil
    // apuntando hacia el jugador en el frame exacto de soltar la flecha.
    protected override void StateAttack(float dt)
    {
        Velocity      = new Vector2(0f, Velocity.Y);
        _attackTimer += dt;

        bool releaseFrame = (_sprite != null && _sprite.Animation == "Attack" && _sprite.Frame >= 7)
            || (_attackTimer >= AttackHitStart && _attackTimer < AttackHitEnd);
        if (releaseFrame && !_hasFiredThisAttack)
        {
            _hasFiredThisAttack = true;
            SpawnProjectile();
        }

        if (_attackFinished || _attackTimer >= AttackDuration)
        {
            _attackTimer        = 0f;
            _attackFinished     = false;
            _hasFiredThisAttack = false;
            _attackCdTimer      = AttackCooldown;

            ChangeState(_playerInSight ? State.Chase : State.Patrol);
        }
    }

    // El arquero puede apuntar a plataformas elevadas (hasta 220px de diferencia en Y)
    protected override void UpdateDetection()
    {
        base.UpdateDetection();
        if (_player == null) return;
        float distX = Mathf.Abs(GlobalPosition.X - _player.GlobalPosition.X);
        float distY = Mathf.Abs(GlobalPosition.Y - _player.GlobalPosition.Y);
        _playerInRange = distX <= AttackRange && distY <= 220f;
    }

    // Instancia el proyectil apuntando en arco balístico hacia el pecho del jugador
    // (funciona tanto en el mismo piso como si el jugador está en una plataforma arriba).
    protected virtual void SpawnProjectile()
    {
        if (ProjectileScene == null || _player == null) return;

        Vector2 spawnPos  = GlobalPosition + new Vector2(_facingDir * 24f, -38f);
        Vector2 targetPos = _player.GlobalPosition + new Vector2(0f, -40f);

        var projectile = ProjectileScene.Instantiate<Node2D>();
        if (projectile is Projectile p)
        {
            p.OwnerTag       = "enemy";
            p.Direction      = targetPos.X >= spawnPos.X ? 1f : -1f;
            p.Damage         = AttackDamage;
            p.CollisionLayer = 64u; // EnemyHitbox (layer 7)
            p.CollisionMask  = 9u;  // World (layer 1) + PlayerHurtbox (layer 4)

            // Cálculo balístico exacto: vy0 = (dy - 0.5 * g * t^2) / t
            float dx = Mathf.Abs(targetPos.X - spawnPos.X);
            float dy = targetPos.Y - spawnPos.Y;
            float t  = Mathf.Clamp(dx / Mathf.Max(p.Speed, 1f), 0.25f, 1.15f);
            float g  = p.ArcGravity > 0f ? p.ArcGravity : 340f;
            float vy0 = (dy - 0.5f * g * t * t) / t;

            // Mantiene siempre un arco limpio que sube para apuntarte y cae con gravedad
            p.InitialVelocityY = Mathf.Clamp(vy0, -460f, -40f);
        }
        GetTree().CurrentScene.AddChild(projectile);
        projectile.GlobalPosition = spawnPos;
    }
}