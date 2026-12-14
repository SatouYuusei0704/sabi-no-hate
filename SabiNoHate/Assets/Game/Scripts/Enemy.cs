using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SabiNoHate
{
    /// <summary>敵1体。EnemyBrain の判断に従って体を動かし、攻撃を出す。どの敵もこの部品を使う。</summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class Enemy : MonoBehaviour, IDamageable
    {
        const float BeamHeight = 1.45f, BeamLength = 42f, BeamSweep = 65f;
        const float DecoySeconds = 16f;
        public static readonly List<Enemy> All = new();

        [SerializeField] EnemyDefinition definition;
        [SerializeField] EnemyBody body;
        [SerializeField] Transform eye;

        readonly HashSet<PlayerCharacter> struck = new();
        readonly List<Pylon> pylons = new();
        NavMeshAgent agent;
        PlayerCharacter target;
        Vector3 direction, leap, home;
        float baseHealth, healthScale = 1f, damageScale = 1f, poise, poiseLimit, calm, decoyLeft, beamHitWait, circleSide = 1f, circleWait;
        float burnLeft, burnPerSecond, frostLeft;
        int shots;
        bool heard, hitWall, moveDone;
        Transform beam, shell;

        public EnemyBrain Brain { get; private set; }
        public EnemyDefinition Definition => definition;
        public EnemyBody Body => body;
        public Element Element { get; private set; }
        public Element Weakness => Elements.WeaknessOf(Element);
        public bool IsDecoy { get; private set; }
        public float Health { get; private set; }
        float MaxHealth => baseHealth * healthScale;
        public float HealthRatio => Health / MaxHealth;
        public bool Alive => Health > 0f;
        public bool Shielded => pylons.Count > 0;
        public IReadOnlyList<Pylon> Pylons => pylons;
        public float PoiseRatio => Mathf.Clamp01(poise / poiseLimit);
        /// <summary>たまっている属性の量(0〜1)と、その種類。</summary>
        public float BuildupRatio { get; private set; }
        public Element BuildupElement { get; private set; }
        public bool Burning => burnLeft > 0f;
        public bool Frozen => frostLeft > 0f;
        public event Action<Enemy> Died;
        /// <summary>画面に出す攻略の合図。</summary>
        public static event Action<string> Hinted;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.speed = definition.speed;
            agent.updateRotation = false;
            Brain = new EnemyBrain(definition, () => UnityEngine.Random.value);
            Brain.Changed += OnStateChanged;
            Brain.Finished += OnFinished;
            Brain.PhaseChanged += _ => Sound.Play(Sound.Roar, transform.position, 1f);
            Setup(Element.Fire, 0);
        }

        /// <param name="level">すでに倒した守護者の数。多いほど強くなる</param>
        public void Setup(Element element, int level, bool decoy = false)
        {
            Element = element;
            IsDecoy = decoy;
            healthScale = decoy ? 1f : Difficulty.Current.HealthScale;
            baseHealth = decoy ? 1f : definition.health * (1f + 0.22f * level);
            Health = MaxHealth;
            damageScale = (decoy ? 0.45f : 1f) * (1f + 0.1f * level);
            poiseLimit = definition.poise;
            decoyLeft = DecoySeconds;
            home = transform.position;
            body.Dress(element, decoy);
        }

        void OnEnable() { All.Add(this); Noise.Made += OnNoise; }
        void OnDisable() { All.Remove(this); Noise.Made -= OnNoise; ClearBeam(); }

        void OnDestroy()
        {
            foreach (var pylon in pylons) if (pylon != null) Destroy(pylon.gameObject);
        }

        void OnNoise(Vector3 position, float radius)
        {
            // 遠くの守護者まで一度に寄ってこないように、聞こえる距離は短めにする
            if ((position - transform.position).magnitude < Mathf.Min(radius, definition.sightRange)) heard = true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || Time.timeScale <= 0f) return; // 開始前と一時停止中は動かない
            if (IsDecoy && Alive && (decoyLeft -= dt) <= 0f) { Vanish(); return; }
            if (Alive)
            {
                ApplyDifficulty();
                TickStatus(dt);
                if (!Alive) return;
                target = NearestPlayer();
                Vector3 to = target != null ? Flat(target.transform.position - transform.position) : Vector3.zero;
                var senses = new EnemySenses
                {
                    HasTarget = target != null,
                    CanSee = target != null && CanSee(target),
                    Heard = heard,
                    Behind = target != null && Vector3.Angle(transform.forward, to) > 105f,
                    HitWall = hitWall,
                    MoveDone = moveDone,
                    TooFar = target != null && Flat(target.transform.position - home).magnitude > definition.leash,
                    Distance = target != null ? Mathf.Max(0f, to.magnitude - (definition.radius - 1.3f)) : float.MaxValue,
                    HealthRatio = HealthRatio,
                };
                heard = hitWall = moveDone = false;
                Brain.Tick(senses, dt);
                if (Alive) Move(to, dt);
            }
            else Brain.Tick(default, dt);
            if (shell != null) shell.Rotate(0f, 40f * dt, 0f);
            body.Animate(Brain, agent.enabled ? agent.velocity.magnitude : 0f, dt);
        }

        /// <summary>途中で難しさが変わっても、残りの割合は変えない。</summary>
        void ApplyDifficulty()
        {
            Brain.Pace = Difficulty.Current.PaceScale;
            float scale = Difficulty.Current.HealthScale;
            if (IsDecoy || scale == healthScale) return;
            float ratio = HealthRatio;
            healthScale = scale;
            Health = MaxHealth * ratio;
        }

        /// <summary>生きているプレイヤーのうち、いちばん近い相手を狙う(協力プレイでも同じ)。</summary>
        PlayerCharacter NearestPlayer()
        {
            PlayerCharacter best = null;
            float bestDistance = float.MaxValue;
            foreach (var player in PlayerCharacter.All)
            {
                if (!player.Alive) continue;
                float distance = Flat(player.transform.position - transform.position).magnitude;
                if (distance < bestDistance) { bestDistance = distance; best = player; }
            }
            return best;
        }

        bool CanSee(PlayerCharacter player)
        {
            Vector3 to = player.Chest - eye.position;
            // 一度見つけたら、少し離れても見失わない
            if (to.magnitude > definition.sightRange * (Brain.State == EnemyState.Idle ? 1f : 1.5f)) return false;
            if (Brain.State == EnemyState.Idle && Vector3.Angle(transform.forward, Flat(to)) > definition.sightAngle * 0.5f) return false;
            return Exposed(player);
        }

        bool Exposed(PlayerCharacter player) =>
            !Physics.Linecast(eye.position, player.Chest, Layers.EnvironmentMask) || !Physics.Linecast(eye.position, player.Eye, Layers.EnvironmentMask);

        // ---- 移動 ----

        void Move(Vector3 to, float dt)
        {
            if (target == null && Brain.State != EnemyState.Idle) return;
            var move = Brain.Move;
            agent.isStopped = Brain.State is not (EnemyState.Chase or EnemyState.Idle);
            agent.speed = definition.speed * (Brain.Phase > 0 ? 1.15f : 1f) * (Frozen ? 0.65f : 1f);
            switch (Brain.State)
            {
                case EnemyState.Idle:
                    agent.SetDestination(home);
                    if (agent.velocity.sqrMagnitude > 0.2f) Turn(Flat(agent.velocity), 200f, dt);
                    if (!IsDecoy) Health = Mathf.Min(MaxHealth, Health + MaxHealth * 0.01f * dt);
                    break;
                case EnemyState.Alert:
                    Turn(to, 300f, dt);
                    break;
                case EnemyState.Chase:
                    Chase(to, dt);
                    Separate(dt);
                    break;
                case EnemyState.Windup:
                    // 予備動作の終わり際には向きを固定する。ここで動けば避けられる
                    if (move.kind is MoveKind.BackKick or MoveKind.Nova) break;
                    bool early = move.kind is MoveKind.Charge or MoveKind.Pounce or MoveKind.Beam;
                    if (Brain.StateTime < Brain.WindupSeconds * (early ? 0.72f : 0.85f)) Turn(to, 280f, dt);
                    if (move.kind == MoveKind.Beam) AimBeam(-BeamSweep, 0.03f, false);
                    break;
                case EnemyState.Active:
                    Act(move, to, dt);
                    break;
            }
        }

        void Chase(Vector3 to, float dt)
        {
            float distance = to.magnitude;
            switch (definition.style)
            {
                case EnemyStyle.Rush:
                    agent.SetDestination(target.transform.position);
                    if (distance < definition.radius + 1.6f) agent.isStopped = true;
                    break;
                case EnemyStyle.Keep:
                    if (distance < definition.keepDistance * 0.65f) agent.SetDestination(transform.position - to.normalized * 6f);
                    else if (distance > definition.keepDistance * 1.4f || !CanSee(target)) agent.SetDestination(target.transform.position);
                    else agent.isStopped = true;
                    break;
                case EnemyStyle.Circle:
                    // 回り込みながら間合いを計る。ときどき逆に回る
                    if ((circleWait -= dt) <= 0f) { circleWait = UnityEngine.Random.Range(1.2f, 2.8f); circleSide = -circleSide; }
                    Vector3 around = Quaternion.Euler(0f, 40f * circleSide, 0f) * -to.normalized;
                    agent.SetDestination(target.transform.position + around * definition.keepDistance);
                    break;
            }
            bool lookAtTarget = definition.style != EnemyStyle.Rush || distance < definition.radius + 4f;
            Turn(lookAtTarget ? to : Flat(agent.desiredVelocity), 260f, dt);
        }

        /// <summary>攻撃中の動き。</summary>
        void Act(MoveSpec move, Vector3 to, float dt)
        {
            float t = Brain.StateTime;
            switch (move.kind)
            {
                case MoveKind.Swipe:
                    agent.Move(transform.forward * (Mathf.Clamp(to.magnitude - definition.radius - 0.8f, 0f, 4.5f) * dt / move.active));
                    Sweep(transform.forward, move.radius, 75f, move.damage, 7f);
                    break;
                case MoveKind.BackKick:
                    Sweep(-transform.forward, move.radius, 80f, move.damage, 13f);
                    break;
                case MoveKind.Charge:
                    Charge(move, dt);
                    break;
                case MoveKind.Pounce:
                    agent.Move(direction * (definition.chargeSpeed * dt));
                    Sweep(direction, move.radius, 110f, move.damage, 8f);
                    break;
                case MoveKind.Slam:
                    agent.Move(leap * dt);
                    break;
                case MoveKind.Beam:
                    AimBeam(Mathf.Lerp(-BeamSweep, BeamSweep, t / move.active), 0.22f, true);
                    beamHitWait -= dt;
                    break;
                case MoveKind.Spit:
                case MoveKind.Volley:
                case MoveKind.Mortar:
                    int due = Mathf.Min(move.count, Mathf.FloorToInt(t / move.active * move.count) + 1);
                    while (shots < due) Shoot(move, shots++);
                    if (move.kind == MoveKind.Volley) Turn(to, 120f, dt);
                    break;
            }
        }

        /// <summary>扇形の近接攻撃。1回の攻撃で、同じ相手には1度だけ当たる。</summary>
        void Sweep(Vector3 facing, float reach, float halfAngle, float damage, float push)
        {
            foreach (var player in PlayerCharacter.All)
            {
                Vector3 to = Flat(player.transform.position - transform.position);
                if (struck.Contains(player) || to.magnitude > reach || player.transform.position.y > transform.position.y + 2.2f) continue;
                if (to.magnitude > definition.radius * 0.6f && Vector3.Angle(facing, to) > halfAngle) continue;
                if (Hurt(player, damage, to.normalized * push + Vector3.up * 2f)) struck.Add(player);
            }
        }

        void Charge(MoveSpec move, float dt)
        {
            Vector3 before = transform.position;
            float step = definition.chargeSpeed * (Frozen ? 0.75f : 1f) * dt;
            bool blocked = Physics.SphereCast(before + Vector3.up - direction * 0.5f, 0.7f, direction, out _, step + definition.radius + 0.4f, Layers.EnvironmentMask);
            if (!blocked) agent.Move(direction * step);
            // 何かに引っかかって進めないときも、ぶつかったとみなす
            bool stuck = Brain.StateTime > 0.1f && Flat(transform.position - before).magnitude < step * 0.3f;
            if (blocked || stuck)
            {
                hitWall = true;
                Fx.Burst(before + direction * (definition.radius + 0.5f) + Vector3.up, -direction, FxKind.Dust, 40);
                Sound.Play(Sound.Crash, before, 1f);
                PlayerCharacter.ShakeAll(before, 0.12f);
                return;
            }
            foreach (var player in PlayerCharacter.All)
            {
                Vector3 to = Flat(player.transform.position - transform.position);
                if (struck.Contains(player) || to.magnitude > definition.radius + 0.7f || Vector3.Angle(direction, to) > 100f) continue;
                if (!Hurt(player, move.damage, direction * 11f + Vector3.up * 4f)) continue;
                struck.Add(player);
                moveDone = true;
            }
        }

        void Shoot(MoveSpec move, int index)
        {
            if (target == null) return;
            Vector3 muzzle = eye.position + transform.forward * (definition.radius * 0.5f);
            Vector3 gap = Flat(target.transform.position - transform.position);
            float damage = move.damage * damageScale;
            switch (move.kind)
            {
                case MoveKind.Spit:
                    // 1発目は足元、残りは逃げ道をふさぐ位置に落とす
                    Vector2 side = index == 0 ? Vector2.zero : UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(2f, 4.5f);
                    Projectile.Lob(muzzle, Flat(target.transform.position) + new Vector3(side.x, 0f, side.y), 0.75f + gap.magnitude * 0.018f, damage, Element);
                    Sound.Play(Sound.Swing, transform.position, 0.8f);
                    break;
                case MoveKind.Volley:
                    float spread = (index - (move.count - 1) * 0.5f) * 1.6f;
                    Projectile.Straight(muzzle, Quaternion.Euler(0f, spread, 0f) * (target.Chest - muzzle).normalized * 27f, damage, Element);
                    Sound.Play(Sound.Crack, transform.position, 0.45f);
                    break;
                case MoveKind.Mortar:
                    Vector2 off = index % 3 == 0 ? Vector2.zero : UnityEngine.Random.insideUnitCircle * 6.5f;
                    Blast.Create(Flat(target.transform.position) + new Vector3(off.x, 0f, off.y), move.radius, 1.15f, damage, Element, index % 3 == 0 && Brain.Phase > 0);
                    if (index == 0) Sound.Play(Sound.Boom, transform.position, 0.7f);
                    break;
            }
        }

        /// <summary>横になぎ払う光線。しゃがむか、物陰に入れば当たらない。</summary>
        void AimBeam(float angle, float width, bool burning)
        {
            Vector3 from = transform.position + Vector3.up * BeamHeight, to = Quaternion.Euler(0f, angle, 0f) * transform.forward;
            float length = Physics.Raycast(from, to, out var wall, BeamLength, Layers.EnvironmentMask) ? wall.distance : BeamLength;
            if (beam == null) beam = Shapes.Spawn("光線", Shapes.Box, null, from, Vector3.one);
            beam.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Paint(Elements.Color(Element) * (burning ? 3f : 1f), true);
            beam.SetPositionAndRotation(from + to * (length * 0.5f), Quaternion.LookRotation(to));
            beam.localScale = new Vector3(width, width, length);
            if (!burning) return;
            if (wall.collider != null) Fx.Burst(wall.point, wall.normal, FxKind.Core, 2);
            if (beamHitWait > 0f) return;
            foreach (var player in PlayerCharacter.All)
            {
                Vector3 gap = Flat(player.transform.position - from);
                float along = Vector3.Dot(gap, to);
                // 振る速さで飛び越さないように、遠いほど太く当てる
                if (along < 0f || along > length + 0.3f || (gap - to * along).magnitude > 0.5f + along * 0.02f || !player.ReachesHeight(from.y)) continue;
                if (Hurt(player, Brain.Move.damage, to * 5f + Vector3.up * 2f)) beamHitWait = 0.6f;
            }
        }

        void ClearBeam() { if (beam != null) Destroy(beam.gameObject); beam = null; }

        // ---- 行動の切り替わり ----

        void OnStateChanged(EnemyState state)
        {
            if (state != EnemyState.Active) ClearBeam();
            body.Hidden = definition.style == EnemyStyle.Circle && state == EnemyState.Chase && !IsDecoy;
            switch (state)
            {
                case EnemyState.Alert: Sound.Play(Sound.Roar, transform.position, 1f); break;
                case EnemyState.Windup: OnWindup(Brain.Move); break;
                case EnemyState.Active: OnActive(Brain.Move); break;
                case EnemyState.Stunned:
                    Sound.Play(Sound.Vent, transform.position, 1f);
                    poise = 0f;
                    break;
                case EnemyState.Dead:
                    agent.enabled = false;
                    Sound.Play(Sound.Crash, transform.position, 1f);
                    break;
            }
        }

        void OnWindup(MoveSpec move)
        {
            switch (move.kind)
            {
                case MoveKind.Charge or MoveKind.Pounce: Sound.Play(Sound.ChargeUp, transform.position, 1f); break;
                case MoveKind.Nova:
                    Sound.Play(Sound.Nova, transform.position, 1f);
                    Hinted?.Invoke("大爆発が来る! 柱や壁の陰に隠れろ");
                    Shapes.Spawn("大爆発の予告", Shapes.Disc, Shapes.Paint(new Color(1f, 0.2f, 0.1f, 0.14f), false), transform.position + Vector3.up * 0.05f, new Vector3(move.radius, 1f, move.radius))
                        .gameObject.AddComponent<Fading>().Seconds = move.windup;
                    break;
                case MoveKind.Beam:
                    Sound.Play(Sound.Beam, transform.position, 1f);
                    Hinted?.Invoke("光線が来る! しゃがむか、物陰へ");
                    break;
                case MoveKind.Swipe or MoveKind.BackKick: break;
                default: Sound.Play(Sound.Growl, transform.position, 1f); break;
            }
        }

        void OnActive(MoveSpec move)
        {
            struck.Clear();
            shots = 0;
            beamHitWait = 0f;
            direction = transform.forward;
            switch (move.kind)
            {
                case MoveKind.Swipe or MoveKind.BackKick or MoveKind.Pounce: Sound.Play(Sound.Swing, transform.position, 1f); break;
                case MoveKind.Slam:
                    Vector3 to = target != null ? Flat(target.transform.position - transform.position) : Vector3.zero;
                    leap = definition.style == EnemyStyle.Keep ? Vector3.zero : Vector3.ClampMagnitude(to, 13f) / move.active;
                    break;
                case MoveKind.Nova: Explode(move); break;
                case MoveKind.Blink: Blink(); break;
                case MoveKind.Decoys: SpawnDecoys(move.count); break;
                case MoveKind.Shield: RaisePylons(move); break;
            }
        }

        void OnFinished(MoveSpec move)
        {
            if (move.kind != MoveKind.Slam) return;
            Vector3 ground = Flat(transform.position);
            Fx.Burst(ground + Vector3.up * 0.2f, Vector3.up, FxKind.Dust, 90);
            Sound.Play(Sound.Slam, transform.position, 1f);
            PlayerCharacter.ShakeAll(transform.position, 0.16f);
            struck.Clear();
            Sweep(transform.forward, definition.radius + 1.4f, 180f, move.damage * 1.3f, 8f);
            for (int i = 0; i < move.count + Brain.Phase; i++)
                Shockwave.Create(ground, definition.radius, move.radius, move.damage * damageScale, Element, i * 0.55f);
        }

        void Explode(MoveSpec move)
        {
            Fx.Burst(eye.position, Vector3.up, FxKind.Core, 200);
            Sound.Play(Sound.Explosion, transform.position, 1f);
            PlayerCharacter.ShakeAll(transform.position, 0.3f);
            foreach (var player in PlayerCharacter.All)
            {
                Vector3 to = Flat(player.transform.position - transform.position);
                if (to.magnitude < move.radius && Exposed(player)) Hurt(player, move.damage, to.normalized * 12f + Vector3.up * 5f, true);
            }
        }

        /// <summary>相手の背後や横へ一瞬で移る。</summary>
        void Blink()
        {
            if (target == null) return;
            Fx.Burst(eye.position, Vector3.up, FxKind.Dust, 40);
            for (int i = 0; i < 8; i++)
            {
                Vector3 side = Quaternion.Euler(0f, UnityEngine.Random.Range(-100f, 100f), 0f) * -target.transform.forward;
                if (!NavMesh.SamplePosition(target.transform.position + side * UnityEngine.Random.Range(6f, 9f), out var spot, 2f, NavMesh.AllAreas)) continue;
                agent.Warp(spot.position);
                transform.rotation = Quaternion.LookRotation(Flat(target.transform.position - spot.position) + Vector3.forward * 0.001f);
                if (Exposed(target)) break;
            }
            Fx.Burst(eye.position, Vector3.up, FxKind.Dust, 40);
            Sound.Play(Sound.Dodge, transform.position, 1f);
        }

        void SpawnDecoys(int count)
        {
            Hinted?.Invoke("分身した! 炉心が光っているのが本物");
            for (int i = 0; i < count; i++)
            {
                Vector3 side = Quaternion.Euler(0f, 360f / (count + 1) * (i + 1), 0f) * transform.forward * 5f;
                if (!NavMesh.SamplePosition(transform.position + side, out var spot, 5f, NavMesh.AllAreas)) continue;
                var decoy = Instantiate(this, spot.position, transform.rotation);
                decoy.Setup(Element, 0, true);
                decoy.heard = true;
                Fx.Burst(decoy.eye.position, Vector3.up, FxKind.Dust, 40);
            }
        }

        void RaisePylons(MoveSpec move)
        {
            Hinted?.Invoke("結界を張った! 周りの柱を壊せ");
            float start = UnityEngine.Random.Range(0f, 360f);
            for (int i = 0; i < move.count; i++)
            {
                Vector3 side = Quaternion.Euler(0f, start + 360f / move.count * i, 0f) * Vector3.forward * move.radius;
                if (!NavMesh.SamplePosition(transform.position + side, out var spot, 6f, NavMesh.AllAreas)) continue;
                // 壁の向こうには出さない。間に壁があれば、その手前に出す
                if (NavMesh.SamplePosition(transform.position, out var here, 3f, NavMesh.AllAreas) && NavMesh.Raycast(here.position, spot.position, out var wall, NavMesh.AllAreas)) spot = wall;
                var pylon = Instantiate(Catalog.Current.Pylon, Flat(spot.position), Quaternion.identity);
                pylon.Setup(this, MaxHealth * 0.045f, Element);
                pylons.Add(pylon);
            }
            if (pylons.Count == 0 || shell != null) return;
            var color = Elements.Color(Element);
            shell = Shapes.Spawn("結界", Shapes.Ball, Shapes.Paint(new Color(color.r, color.g, color.b, 0.24f), false), transform.position + Vector3.up * definition.radius, Vector3.one * (definition.radius * 2f), transform);
        }

        public void PylonBroken(Pylon pylon)
        {
            if (!pylons.Remove(pylon) || pylons.Count > 0 || !Alive) return;
            if (shell != null) Destroy(shell.gameObject);
            shell = null;
            Brain.Stun(definition.stunSeconds * 1.3f);
        }

        // ---- ダメージ ----

        bool Hurt(PlayerCharacter player, float damage, Vector3 push, bool unavoidable = false) => player.TakeHit(damage * damageScale, push, Element, unavoidable);

        public DamageResult ApplyDamage(in DamageInfo info)
        {
            if (!Alive) return default;
            heard = true;
            if (IsDecoy) { Vanish(); return new DamageResult(1f, false, false); }

            bool core = info.Zone == HitZone.Core;
            float multiplier = info.Zone switch
            {
                HitZone.Armor => definition.armorMultiplier,
                HitZone.Core => Brain.CoreOpen ? definition.openCoreMultiplier : definition.closedCoreMultiplier,
                _ => Brain.CoreOpen ? 1.25f : 1f,
            };
            if (info.Element != Element.None && info.Element == Weakness) multiplier *= 1.3f;
            if (Frozen) multiplier *= 1.2f;
            if (Shielded) multiplier *= 0.04f;
            else
            {
                // 予備動作中の炉心を撃てば、攻撃を止められる
                float power = info.Stagger * (core ? 2f : info.Zone == HitZone.Armor ? 0.5f : 1f);
                if (core && Brain.State == EnemyState.Windup) power *= definition.counter;
                AddPoise(power);
                AddBuildup(info.Element, info.Buildup * (core ? 1.5f : 1f));
                if (info.Part != null && info.Part.Wear(info.Amount, definition.plateHealth)) BreakPlate(info.Point);
            }
            return Lose(info.Amount * multiplier, core);
        }

        DamageResult Lose(float amount, bool weak)
        {
            if (!Alive) return default;
            float dealt = Mathf.Min(Health, amount);
            Health -= dealt;
            if (Health > 0f) return new DamageResult(dealt, weak, false);
            Health = 0f;
            ClearBeam();
            Brain.Die();
            Died?.Invoke(this);
            return new DamageResult(dealt, weak, true);
        }

        void AddPoise(float amount)
        {
            if (!Alive || Brain.State == EnemyState.Stunned) return;
            calm = 3f;
            poise += amount;
            if (poise < poiseLimit) return;
            poiseLimit *= 1.2f; // 崩すたびに崩れにくくなる
            Brain.Stun(definition.stunSeconds);
        }

        void BreakPlate(Vector3 at)
        {
            Fx.Burst(at, Vector3.up, FxKind.Spark, 45);
            Sound.Play(Sound.PlateBreak, at, 1f);
            ScrapPickup.Burst(at, 40);
            AddPoise(18f);
            Hinted?.Invoke("装甲を壊した! むき出しの所は弾がよく効く");
        }

        void AddBuildup(Element element, float amount)
        {
            if (element == Element.None || amount <= 0f) return;
            if (BuildupElement != element) { BuildupElement = element; BuildupRatio = 0f; }
            BuildupRatio += amount * (element == Weakness ? 1.5f : element == Element ? 0.5f : 1f) / 100f;
            if (BuildupRatio < 1f) return;
            BuildupRatio = 0f;
            Fx.Burst(eye.position, Vector3.up, FxKind.Core, 50);
            Sound.Play(Sound.Explosion, transform.position, 0.8f);
            switch (element)
            {
                case Element.Fire: burnLeft = 6f; burnPerSecond = MaxHealth * 0.009f; break;
                case Element.Frost: frostLeft = 8f; break;
                case Element.Shock: AddPoise(poiseLimit * 0.45f); Lose(MaxHealth * 0.015f, false); break;
            }
        }

        void TickStatus(float dt)
        {
            frostLeft -= dt;
            if ((calm -= dt) <= 0f) poise = Mathf.Max(0f, poise - 7f * dt);
            if (burnLeft <= 0f) return;
            burnLeft -= dt;
            if (UnityEngine.Random.value < dt * 12f) Fx.Burst(eye.position + UnityEngine.Random.insideUnitSphere * definition.radius, Vector3.up, FxKind.Core, 3);
            Lose(burnPerSecond * dt, false);
        }

        /// <summary>嵐にのまれたときや、分身が消えるとき。報酬は出ない。</summary>
        public void Vanish()
        {
            Health = 0f;
            Fx.Burst(eye.position, Vector3.up, FxKind.Dust, 60);
            Destroy(gameObject);
        }

        // ---- 共通 ----

        /// <summary>プレイヤーと体が重ならないように、やわらかく押し出す。</summary>
        void Separate(float dt)
        {
            foreach (var player in PlayerCharacter.All)
            {
                Vector3 to = Flat(player.transform.position - transform.position);
                float overlap = definition.radius + 0.5f - to.magnitude;
                if (overlap > 0f) player.Nudge((to.sqrMagnitude > 0.01f ? to.normalized : transform.forward) * Mathf.Min(overlap, 8f * dt));
            }
        }

        void Turn(Vector3 toward, float degreesPerSecond, float dt)
        {
            if (toward.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toward), degreesPerSecond * dt);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
