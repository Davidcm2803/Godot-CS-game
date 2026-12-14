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
        if (!_playerInSight)
        {
            ChangeState(State.Patrol);
            return;
        }

        float distance = Mathf.Abs(_player.GlobalPosition.X - GlobalPosition.X);
        _facingDir = (_player.GlobalPosition.X >= GlobalPosition.X) ? 1 : -1;
        UpdateSpriteFacing();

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

    // En vez de activar un Hitbox cuerpo a cuerpo, instancia un proyectil
    // apuntando hacia el jugador durante la ventana de ataque.
    protected override void StateAttack(float dt)
    {
        Velocity      = new Vector2(0f, Velocity.Y);
        _attackTimer += dt;

        bool enteringHitWindow = _attackTimer >= AttackHitStart && _attackTimer < AttackHitEnd;
        if (enteringHitWindow && !_hasFiredThisAttack)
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

    // Instancia el proyectil apuntando hacia donde mira el enemigo.
    // TODO: ajustar según cómo esté armado tu script de proyectil (dirección,
    // velocidad, daño). Dejo un ejemplo comentado de cómo pasarle los datos.
    protected virtual void SpawnProjectile()
    {
        if (ProjectileScene == null || _player == null) return;

        var projectile = ProjectileScene.Instantiate<Node2D>();
        if (projectile is Projectile p)
        {
            p.OwnerTag       = "enemy";
            p.Direction      = _facingDir;
            p.Damage         = AttackDamage;
            p.CollisionLayer = 64u; // EnemyHitbox (layer 7)
            p.CollisionMask  = 9u;  // World (layer 1) + PlayerHurtbox (layer 4)
        }
        GetTree().CurrentScene.AddChild(projectile);
        projectile.GlobalPosition = GlobalPosition + new Vector2(_facingDir * 30f, -45f);
    }
}