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
    // Ventana de golpe EXACTA por frame de animación "Attack" (>=0 tiene prioridad sobre los segundos)
    [Export] public int   AttackHitStartFrame { get; set; } = -1;
    [Export] public int   AttackHitEndFrame   { get; set; } = -1;
    // Respaldo en segundos (solo se usa si AttackHitStartFrame < 0)
    [Export] public float AttackHitStart { get; set; } = 0.48f;
    [Export] public float AttackHitEnd   { get; set; } = 0.68f;
    // Tiempo de espera entre ataques
    [Export] public float AttackCooldown { get; set; } = 0.8f;
    // Duración del estado de daño recibido
    [Export] public float HurtDuration   { get; set; } = 0.35f;
    // Fuerza del empuje al recibir un golpe
    [Export] public float KnockbackForce { get; set; } = 180f;

    // Tiempo de telegrafía antes de atacar (exportado para diferenciar ninja vs bruto)
    [Export] public float PreAttackDuration { get; set; } = 0.15f;
    // Duración mínima de parálisis cuando el jugador hace parry a este enemigo
    [Export] public float ParryStunDuration { get; set; } = 1.35f;

    [ExportGroup("Tutorial")]
    // Si true: enemigo de práctica inofensivo (0 daño, no camina, siempre mira al jugador)
    [Export] public bool IsTutorialDummy      { get; set; } = false;
    // Si true (junto a IsTutorialDummy): se queda quieto y solo lanza golpes de práctica (0 daño) para practicar Parry (Q)
    [Export] public bool TutorialParryTrainer { get; set; } = false;

    [ExportGroup("Contact & Spacing (estilo Blasphemous)")]
    // Si true, tocar el cuerpo de un enemigo activo hace daño de contacto (50% del ataque)
    [Export] public bool  DealContactDamage       { get; set; } = true;
    [Export] public float ContactDamageMultiplier { get; set; } = 0.5f;
    // Distancia mínima horizontal en el mismo piso para mantener un duelo cómodo sin pegarse encima
    [Export] public float MinPlayerSpacingX       { get; set; } = 74f;

    protected float _attackTimer         = 0f;
    protected float _attackCdTimer       = 0f;
    protected float _hurtTimer           = 0f;
    protected float _currentHurtDuration = 0.35f;
    protected float _preAttackTimer      = 0f;
    protected float _stunTimer           = 0f;
    protected bool  _attackFinished      = false;

    // Jalón y cambio de lado provocado por el ataque de Clic Derecho del jugador (AttackB)
    protected float _pullTimer           = 0f;
    protected float _pullVelocityX       = 0f;
    protected float _pullPushVelocityX   = 0f;
    protected bool  IsBeingPulled        => _pullTimer > 0f;

    // Las subclases pesadas (EnemyBrute) pueden activar hiper-armadura durante sus ataques
    protected virtual bool HasSuperArmor => false;

    // Pausa muy breve antes de atacar para telegrafiar el golpe
    protected virtual void StatePreAttack(float dt)
    {
        Velocity         = new Vector2(0f, Velocity.Y);
        _preAttackTimer += dt;

        // Sigue orientándose al jugador durante la telegrafía (con zona muerta + cooldown anti-espejo)
        if (_player != null)
            SetFacingToward(_player.GlobalPosition.X);

        if (_preAttackTimer >= PreAttackDuration)
        {
            _preAttackTimer = 0f;
            ChangeState(State.Attack);
        }
    }

    // True estrictamente mientras el enemigo está en State.Attack y su hitbox de arma está activo
    public bool IsAttackHitActive =>
        _state == State.Attack &&
        _attackHitbox != null &&
        _attackHitbox.IsActive;

    /// <summary>
    /// Activa o desactiva AttackHitbox sincronizado al frame exacto donde impacta el arma.
    /// </summary>
    protected void UpdateAttackHitboxWindow()
    {
        if (_attackHitbox == null) return;

        if (_state != State.Attack)
        {
            if (_attackHitbox.IsActive)
                _attackHitbox.Deactivate();
            return;
        }

        bool active;
        if (AttackHitStartFrame >= 0 && AttackHitEndFrame >= AttackHitStartFrame && _sprite != null)
        {
            // Extra-seguridad: si el arma no pega en el frame 0, bloquea activación prematura
            // en el primer tick de entrada a State.Attack.
            bool earlyGuard = AttackHitStartFrame > 0 && _attackTimer < 0.05f;
            active = !earlyGuard &&
                     _sprite.Animation == "Attack" &&
                     _sprite.Frame >= AttackHitStartFrame &&
                     _sprite.Frame <= AttackHitEndFrame;
        }
        else
        {
            active = _attackTimer >= AttackHitStart && _attackTimer < AttackHitEnd;
        }

        if (active)
        {
            _attackHitbox.Damage        = IsTutorialDummy ? 0f : AttackDamage;
            if (IsTutorialDummy) _attackHitbox.PostureDamage = 0f;
            _attackHitbox.Activate();
        }
        else if (_attackHitbox.IsActive)
        {
            _attackHitbox.Deactivate();
        }
    }

    // Activa el hitbox durante los frames exactos de impacto del arma
    protected virtual void StateAttack(float dt)
    {
        Velocity      = new Vector2(0f, Velocity.Y);
        _attackTimer += dt;

        UpdateAttackHitboxWindow();

        // Termina cuando la animación avisa o el timer vence
        if (_attackFinished || _attackTimer >= AttackDuration)
        {
            _attackTimer    = 0f;
            _attackFinished = false;
            _attackCdTimer  = AttackCooldown;
            _attackHitbox?.Deactivate();

            if (_playerInSight)
                ChangeState(State.Chase);
            else
                ChangeState(State.Patrol);
        }
    }

    // Aplica knockback hacia atrás (o arrastre por jalón de AttackB) y espera antes de volver a actuar
    protected virtual void StateHurt(float dt)
    {
        if (!UpdatePullMotion(dt))
            Velocity = new Vector2(Mathf.MoveToward(Velocity.X, 0f, KnockbackForce * dt * 5f), Velocity.Y);

        _hurtTimer += dt;

        float dur = _currentHurtDuration > 0f ? _currentHurtDuration : HurtDuration;
        if (_hurtTimer >= dur && !IsBeingPulled)
        {
            _hurtTimer           = 0f;
            _currentHurtDuration = HurtDuration;
            ChangeState(_playerInSight ? State.Chase : State.Patrol);
        }
    }

    // El enemigo queda paralizado tras un Parry o rotura de postura
    protected virtual void StateStunned(float dt)
    {
        if (!UpdatePullMotion(dt))
            Velocity = new Vector2(Mathf.MoveToward(Velocity.X, 0f, KnockbackForce * dt * 6f), Velocity.Y);

        if (_stunTimer > 0f)
        {
            _stunTimer -= dt;
            // Pulso dorado sutil mientras está paralizado para que sea 100% obvio
            if (_sprite != null)
            {
                float pulse = 0.85f + 0.25f * Mathf.Sin(_stunTimer * 18f);
                _sprite.Modulate = new Color(1.25f * pulse, 1.05f * pulse, 0.55f, 1f);
            }
        }

        // Sale de parálisis cuando vencen tanto el stun por parry como la rotura de postura
        bool postureStillStunned = _posture != null && _posture.IsStunned;
        if (_stunTimer <= 0f && !postureStillStunned)
        {
            if (_sprite != null) _sprite.Modulate = BaseSpriteTint;
            ChangeState(_playerInSight ? State.Chase : State.Patrol);
        }
    }

    /// <summary>
    /// Llamado por PlayerParry cuando el jugador logra hacer parry a un golpe de este enemigo.
    /// Interrumpe el ataque al instante, paraliza al enemigo (State.Stunned),
    /// aplica retroceso y daño de postura.
    /// </summary>
    public virtual void OnParried(float postureDamage, float stunDuration, Vector2 parryOrigin)
    {
        if (_state == State.Dead) return;

        _pullTimer      = 0f;
        _attackHitbox?.Deactivate();
        _attackTimer    = 0f;
        _preAttackTimer = 0f;
        _attackFinished = false;
        _attackCdTimer  = Mathf.Max(_attackCdTimer, AttackCooldown);

        _posture?.AddParryPostureDamage(postureDamage);

        float recoilDir = GlobalPosition.X < parryOrigin.X ? -1f : 1f;
        Velocity = new Vector2(recoilDir * KnockbackForce * 0.65f, 0f);

        float finalStun = Mathf.Max(stunDuration, ParryStunDuration);
        _stunTimer = Mathf.Max(_stunTimer, finalStun);

        if (_sprite != null)
            _sprite.Modulate = new Color(1.8f, 1.5f, 0.65f, 1f);

        ChangeState(State.Stunned);
    }

    /// <summary>
    /// Avanza el arrastre horizontal de AttackB (clic derecho) y aplica el empujón final
    /// al cruzar al lado opuesto del jugador.
    /// </summary>
    protected bool UpdatePullMotion(float dt)
    {
        if (_pullTimer <= 0f) return false;

        _pullTimer -= dt;
        if (_pullTimer > 0f)
        {
            Velocity = new Vector2(_pullVelocityX, Velocity.Y);
        }
        else
        {
            _pullTimer = 0f;
            Velocity   = new Vector2(_pullPushVelocityX, Velocity.Y);
            if (_sprite != null && _state != State.Stunned)
                _sprite.Modulate = BaseSpriteTint;
        }
        return true;
    }

    /// <summary>
    /// Jala al enemigo hacia el lado opuesto de donde mira el jugador y lo empuja
    /// alejándolo (ej: si miras a la derecha, lo jala a tu izquierda y lo empuja).
    /// No aplica para jefes (CanBePulled == false).
    /// </summary>
    public virtual void PullAndTossBehind(
        Vector2 playerPos,
        int playerFacingDir,
        float behindOffsetX,
        float pushSpeed,
        float sweepDuration)
    {
        if (_state == State.Dead || !CanBePulled) return;

        int throwDir = playerFacingDir >= 0 ? -1 : 1; // derecha (+1) -> jala a izquierda (-1), y viceversa
        float targetX = playerPos.X + throwDir * behindOffsetX;
        float deltaX  = targetX - GlobalPosition.X;

        // Si ya estaba detrás o muy cerca del destino, igual garantiza un desplazamiento limpio en throwDir
        if (deltaX * throwDir < behindOffsetX * 0.65f)
            deltaX = throwDir * behindOffsetX * 0.85f;

        float dur          = Mathf.Max(sweepDuration, 0.08f);
        _pullVelocityX     = deltaX / dur;
        _pullPushVelocityX = throwDir * pushSpeed;
        _pullTimer         = dur;

        // Cancela cualquier ataque enemigo en curso
        _attackHitbox?.Deactivate();
        _attackTimer    = 0f;
        _preAttackTimer = 0f;
        _attackFinished = false;

        // Pequeño arco al cruzar (solo enemigos terrestres; voladores sin gravedad mantienen Y = 0)
        float liftY = (this is EnemyFlying) ? 0f : -95f;
        Velocity = new Vector2(_pullVelocityX, liftY);

        if (_sprite != null && _state != State.Stunned)
            _sprite.Modulate = new Color(1.2f, 0.85f, 1.55f, 1f);

        if (_state != State.Stunned)
        {
            _hurtTimer           = 0f;
            _currentHurtDuration = Mathf.Max(HurtDuration, dur + 0.24f);
            ChangeState(State.Hurt);
        }
    }

    /// <summary>
    /// Sistema de contacto y separación limpio estilo Blasphemous:
    ///   1) Permite SALTAR libremente por encima de cualquier enemigo sin recibir daño
    ///      (si el jugador está en el aire o más arriba que el enemigo, no hay contacto).
    ///   2) Nunca consume tu Parry (si estás en ventana de Parry, espera el golpe real del arma).
    ///   3) Mantiene separación horizontal suave en el mismo piso sin oscilar (sin efecto espejo).
    ///   4) Solo si caminás directo contra el torso del enemigo en el mismo piso aplica 50% daño.
    /// </summary>
    protected virtual void ApplyBodySpacingAndContactDamage(float dt)
    {
        if (IsTutorialDummy) return;
        if (_state == State.Dead || _state == State.Stunned || _state == State.Evade || IsBeingPulled) return;
        if (_player == null || !IsInstanceValid(_player)) return;

        var pc = _player as PlayerController;
        if (pc != null && (pc.CurrentState == PlayerController.State.Dead ||
                           pc.CurrentState == PlayerController.State.Dashing))
            return;

        // Si el jugador está saltando / en el aire o por encima del enemigo: puede brincar libremente!
        bool playerInAirOrAbove = (pc != null && !pc.IsOnFloor()) ||
                                  (_player.GlobalPosition.Y < GlobalPosition.Y - 16f);
        if (playerInAirOrAbove) return;

        float dx    = _player.GlobalPosition.X - GlobalPosition.X;
        float absDx = Mathf.Abs(dx);
        float absDy = Mathf.Abs(_player.GlobalPosition.Y - GlobalPosition.Y);

        float bodyHalfW = 24f;
        if (_bodyCollision?.Shape is RectangleShape2D rect)
            bodyHalfW = rect.Size.X * 0.5f;

        // 1) Separación suave sin rebote oscilante (frena el avance hacia el jugador)
        if (MinPlayerSpacingX > 0f && absDy < 24f && absDx < MinPlayerSpacingX)
        {
            if ((dx >= 0f && Velocity.X > 0f) || (dx < 0f && Velocity.X < 0f))
                Velocity = new Vector2(0f, Velocity.Y);
        }

        // 2) Nunca gastar el Parry del jugador con daño de contacto (deja que parree el arma!)
        if (pc != null && pc.ParryWindowActive) return;

        // 3) Daño por contacto físico solo estando ambos al mismo nivel y pegados cuerpo a cuerpo
        if (DealContactDamage && absDy < 20f && absDx < (bodyHalfW + 8f))
        {
            var playerHurtbox = _player.GetNodeOrNull<Hurtbox>("Hurtbox");
            if (playerHurtbox != null && !playerHurtbox.IsInvincible)
            {
                float contactDmg     = Mathf.Max(1f, Mathf.Round(AttackDamage * ContactDamageMultiplier));
                float contactPosture = Mathf.Max(2f, Mathf.Round(AttackDamage * 0.35f));
                playerHurtbox.ReceiveHit(contactDmg, contactPosture, GlobalPosition);
            }
        }
    }

    // Recibe un golpe, aplica knockback y cambia al estado de daño
    protected virtual void OnHitReceived(float damage, Vector2 hitPos)
    {
        if (_state == State.Dead) return;

        // Si está paralizado (Stunned), recibe un destello de contraataque pero sigue stunneado
        if (_state == State.Stunned)
        {
            FlashHit();
            return;
        }

        // Hiper-armadura (ej. EnemyBrute en medio de un golpe pesado): recibe daño pero no interrumpe su ataque
        if (HasSuperArmor && (_state == State.PreAttack || _state == State.Attack))
        {
            FlashHit();
            return;
        }

        if (_state == State.Hurt) return;

        float knockDir       = GlobalPosition.X < hitPos.X ? -1f : 1f;
        Velocity             = new Vector2(knockDir * KnockbackForce, 0f);
        _hurtTimer           = 0f;
        _currentHurtDuration = HurtDuration;
        _attackHitbox?.Deactivate();
        ChangeState(State.Hurt);
    }

    protected void FlashHit()
    {
        if (_sprite == null) return;
        _sprite.Modulate = new Color(1.6f, 0.8f, 0.8f, 1f);
        var tw = CreateTween();
        tw.TweenProperty(_sprite, "modulate", BaseSpriteTint, 0.14f);
    }

    // El enemigo muere — apaga hitbox definitivamente, registra su muerte persistente y reproduce Death
    private void OnDied()
    {
        if (_state == State.Dead) return;

        SceneTransition.Instance?.MarkEnemyDefeated(GetPersistentId());
        _attackHitbox?.DisablePermanently();

        // Detiene todo movimiento y cualquier jalón en curso inmediatamente
        _pullTimer = 0f;
        Velocity   = Vector2.Zero;

        // Mantiene colisión solo con el suelo (layer 1) para que nunca se hunda al morir,
        // pero apaga su propia capa (layer 0) para no bloquear al jugador.
        SetDeferred(CharacterBody2D.PropertyName.CollisionMask, 1u);
        SetDeferred(CharacterBody2D.PropertyName.CollisionLayer, 0u);
        _hurtbox?.SetDeferred(Area2D.PropertyName.Monitorable, false);

        // Oculta la barra de vida y restaura tinte normal
        if (_healthBar != null) _healthBar.Visible = false;
        if (_sprite != null)    _sprite.Modulate   = BaseSpriteTint;

        // Failsafe: calcula la duración real de "Death" para asegurar QueueFree aunque falle la señal
        _deathFadeStarted   = false;
        _deathFailsafeTimer = 1.4f;
        if (_sprite?.SpriteFrames != null && _sprite.SpriteFrames.HasAnimation("Death"))
        {
            int   cnt = _sprite.SpriteFrames.GetFrameCount("Death");
            float fps = (float)_sprite.SpriteFrames.GetAnimationSpeed("Death");
            if (cnt > 0 && fps > 0f)
                _deathFailsafeTimer = (cnt / fps) + 0.45f;
        }

        ChangeState(State.Dead);
    }

    // La postura se rompe, el enemigo queda stunneado por más tiempo
    private void OnPostureBroken()
    {
        if (_state == State.Dead) return;
        _attackHitbox?.Deactivate();
        _stunTimer = Mathf.Max(_stunTimer, _posture != null ? _posture.StunDuration : 1.8f);
        ChangeState(State.Stunned);
    }

    // La postura se restaura, el enemigo vuelve a actuar si ya terminó el stun por parry
    private void OnPostureRestored()
    {
        if (_state == State.Dead) return;
        if (_state == State.Stunned && _stunTimer <= 0f)
        {
            if (_sprite != null) _sprite.Modulate = BaseSpriteTint;
            ChangeState(_playerInSight ? State.Chase : State.Patrol);
        }
    }
}