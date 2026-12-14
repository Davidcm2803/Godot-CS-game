using Godot;

/// <summary>
/// Parte parcial de EnemyAI: combate. Telegrafía el golpe (PreAttack), activa
/// el hitbox durante la ventana de ataque, y maneja recibir daño, quedar
/// stunneado por rotura de postura, y la muerte.
///
/// StateAttack es "protected virtual": EnemyRanged lo sobreescribe para
/// spawnear un proyectil en vez de usar el Hitbox cuerpo a cuerpo.
/// </summary>
public partial class EnemyAI
{
    [ExportGroup("Combat")]
    // Daño del ataque cuerpo a cuerpo. OJO: este valor queda guardado acá,
    // pero quien aplica el daño de verdad es el Hitbox. Revisá el TODO
    // dentro de StateAttack para conectarlo con tu Hitbox.cs.
    [Export] public float AttackDamage { get; set; } = 10f;
    // Duración total del ataque, se calcula automáticamente desde la animación
    [Export] public float AttackDuration { get; set; } = 0.60f;
    // Momento en que el hitbox se activa durante el ataque (coincide con el tajo real)
    [Export] public float AttackHitStart { get; set; } = 0.48f;
    // Momento en que el hitbox se desactiva durante el ataque
    [Export] public float AttackHitEnd   { get; set; } = 0.68f;
    // Tiempo de espera entre ataques
    [Export] public float AttackCooldown { get; set; } = 0.8f;
    // Duración del estado de daño recibido
    [Export] public float HurtDuration   { get; set; } = 0.35f;
    // Fuerza del empuje al recibir un golpe
    [Export] public float KnockbackForce { get; set; } = 180f;

    protected float _attackTimer     = 0f;
    protected float _attackCdTimer   = 0f;
    protected float _hurtTimer       = 0f;
    protected float _preAttackTimer  = 0f;
    protected bool  _attackFinished  = false;

    // Tiempo de telegrafía antes de atacar
    protected const float PreAttackDuration = 0.15f;

    // Pausa muy breve antes de atacar para telegrafiar el golpe
    protected virtual void StatePreAttack(float dt)
    {
        Velocity         = new Vector2(0f, Velocity.Y);
        _preAttackTimer += dt;

        // Sigue orientándose al jugador durante la telegrafía (con zona muerta anti-espejo)
        if (_player != null)
        {
            float dx = _player.GlobalPosition.X - GlobalPosition.X;
            if (Mathf.Abs(dx) > 16f)
            {
                _facingDir = dx > 0 ? 1 : -1;
                UpdateSpriteFacing();
            }
        }

        if (_preAttackTimer >= PreAttackDuration)
        {
            _preAttackTimer = 0f;
            ChangeState(State.Attack);
        }
    }

    // Activa el hitbox durante la ventana de golpe y espera que termine la
    // animación. EnemyRanged sobreescribe esto para disparar un proyectil.
    protected virtual void StateAttack(float dt)
    {
        Velocity      = new Vector2(0f, Velocity.Y);
        _attackTimer += dt;

        if (_attackTimer >= AttackHitStart && _attackTimer < AttackHitEnd)
        {
            if (DebugLogs)
                GD.Print($"[EnemyAI] StateAttack — ventana activa, timer={_attackTimer:F2}");

            if (_attackHitbox != null)
            {
                _attackHitbox.Damage = AttackDamage;
                _attackHitbox.Activate();
            }
        }
        if (_attackTimer >= AttackHitEnd)
            _attackHitbox?.Deactivate();

        // Termina cuando la animación avisa o el timer vence
        if (_attackFinished || _attackTimer >= AttackDuration)
        {
            _attackTimer    = 0f;
            _attackFinished = false;
            _attackCdTimer  = AttackCooldown;
            _attackHitbox?.Deactivate();

            // Obsesión: si el jugador sigue en rango vuelve a Chase para reagrupar
            // Chase se encargará de atacar de nuevo cuando el cooldown termine
            if (_playerInSight)
                ChangeState(State.Chase);
            else
                ChangeState(State.Patrol);
        }
    }

    // Aplica knockback hacia atrás y espera antes de volver a actuar
    protected virtual void StateHurt(float dt)
    {
        Velocity    = new Vector2(Mathf.MoveToward(Velocity.X, 0f, KnockbackForce * dt * 5f), Velocity.Y);
        _hurtTimer += dt;

        if (_hurtTimer >= HurtDuration)
        {
            _hurtTimer = 0f;
            ChangeState(_playerInSight ? State.Chase : State.Patrol);
        }
    }

    // El enemigo queda paralizado hasta que PostureSystem restaure la postura
    protected virtual void StateStunned(float dt)
    {
        Velocity = new Vector2(0f, Velocity.Y);
    }

    // Recibe un golpe, aplica knockback y cambia al estado de daño
    private void OnHitReceived(float damage, Vector2 hitPos)
    {
        // Bloquea re-triggers mientras ya está en Hurt: evita que un golpe
        // duplicado en el mismo frame resetee el knockback una y otra vez.
        if (_state == State.Dead || _state == State.Stunned || _state == State.Hurt) return;

        float knockDir = GlobalPosition.X < hitPos.X ? -1f : 1f;
        Velocity        = new Vector2(knockDir * KnockbackForce, 0f);
        _hurtTimer      = 0f;
        _attackHitbox?.Deactivate();
        ChangeState(State.Hurt);
    }

    // El enemigo muere — apaga hitbox definitivamente, registra su muerte persistente y reproduce Death
    private void OnDied()
    {
        SceneTransition.Instance?.MarkEnemyDefeated(GetPersistentId());
        _attackHitbox?.DisablePermanently();

        // Detiene todo movimiento inmediatamente
        Velocity = Vector2.Zero;

        // Mantiene colisión solo con el suelo (layer 1) para que nunca se hunda al morir,
        // pero apaga su propia capa (layer 0) para no bloquear al jugador.
        SetDeferred(CharacterBody2D.PropertyName.CollisionMask, 1u);
        SetDeferred(CharacterBody2D.PropertyName.CollisionLayer, 0u);
        _hurtbox?.SetDeferred(Area2D.PropertyName.Monitorable, false);

        // Oculta la barra de vida
        if (_healthBar != null) _healthBar.Visible = false;

        ChangeState(State.Dead);
    }

    // La postura se rompe, el enemigo queda stunneado
    private void OnPostureBroken()
    {
        _attackHitbox?.Deactivate();
        ChangeState(State.Stunned);
    }

    // La postura se restaura, el enemigo vuelve a actuar agresivamente
    private void OnPostureRestored()
    {
        if (_state == State.Stunned)
            ChangeState(_playerInSight ? State.Chase : State.Patrol);
    }
}