using System;
using System.Collections.Generic;
using UnityEngine;

namespace SabiNoHate
{
    /// <summary>プレイヤー1人分。PlayerCommand を受け取って、移動・視点・射撃・回避・回復・拾う操作を行う。</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerCharacter : MonoBehaviour, IDamageable
    {
        /// <summary>いま居るプレイヤー全員。敵はこの一覧から狙う相手を選ぶ。</summary>
        public static readonly List<PlayerCharacter> All = new();

        const float StandHeight = 1.8f, CrouchHeight = 1.2f, EyeBelowTop = 0.14f;
        const float WalkSpeed = 4.8f, SprintSpeed = 7.8f, CrouchSpeed = 2.4f, AimSpeed = 3.2f;
        const float Gravity = 20f, JumpSpeed = 6.4f;
        const float HipFov = 72f;
        const float HealSeconds = 1.3f, HealShare = 0.5f;
        const float DodgeSeconds = 0.26f, DodgeSpeed = 15f, SafeSeconds = 0.3f, DodgeRefill = 1.4f;
        const float SwapSeconds = 0.35f;
        static readonly Color Gold = new(1f, 0.74f, 0.2f);

        [SerializeField] WeaponDefinition weapon;
        [SerializeField] Camera view;
        [SerializeField] GunModel[] guns; // WeaponKind の順
        [SerializeField] Light muzzleFlash;

        readonly Recoil recoil = new();
        CharacterController body;
        GunModel gun;
        Vector3 velocity, knockback, gunRest, dodgeDirection;
        float height = StandHeight, aim, gunKick, shake, healLeft, bob, flash;
        float dodgeLeft, safeLeft, dodgeRefill, swapLeft, interactHeld, afterDodge;
        float burnLeft, chillLeft, shockLeft, burnTick, lastMaxHealth;
        int hitsToBlast = 8;
        bool emptyClicked, triggerHeld, interactUsed;

        public ICommandSource Commands { get; set; }
        public Loadout Loadout { get; private set; }
        public WeaponItem Held => Loadout.Weapon;
        public WeaponDefinition Weapon => Held.Definition;
        public WeaponState Ammo => Held.Ammo;
        public float Health { get; private set; }
        public float MaxHealth => Loadout.MaxHealth;
        public bool Alive => Health > 0f;
        public bool Grounded { get; private set; }
        public bool Healing => healLeft > 0f;
        public float HealProgress => Healing ? 1f - healLeft / HealSeconds : 0f;
        public float AimAmount => aim;
        public float Spread { get; private set; }
        public int MaxDodges => 2 + (int)Loadout.Stats[Stat.Dodges];
        public int Dodges { get; private set; } = 2;
        public bool Burning => burnLeft > 0f;
        public bool Chilled => chillLeft > 0f;
        public bool Shocked => shockLeft > 0f;
        /// <summary>いま F で使える物。なければ null。</summary>
        public Interactable Focus { get; private set; }
        public float InteractProgress => Focus != null && Focus.HoldSeconds > 0f ? Mathf.Clamp01(interactHeld / Focus.HoldSeconds) : 0f;
        public Camera View => view;
        public Vector3 Eye => view.transform.position;
        public Vector3 Chest => transform.position + Vector3.up * (height * 0.65f);

        /// <summary>構えて拡大しているぶん、視点の動きも同じ割合で細かくする。</summary>
        public float LookScale => Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(HipFov * 0.5f * Mathf.Deg2Rad);

        public event Action<DamageResult, Vector3> HitEnemy;
        /// <summary>攻撃を受けた。引数は押された向き。</summary>
        public event Action<Vector3> Hurt;
        /// <summary>画面に出す短い知らせ。</summary>
        public event Action<string, Color> Noticed;
        public event Action Died;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            Commands = GetComponent<ICommandSource>();
            Loadout = new Loadout(new WeaponItem(weapon, Rarity.Common, Element.None));
            Health = lastMaxHealth = MaxHealth;
            Loadout.Changed += OnLoadoutChanged;
            gunRest = guns[0].transform.localPosition;
            muzzleFlash.enabled = false;
            ShowGun();
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>最大体力が増えたら、その分だけ今の体力も増やす。</summary>
        void OnLoadoutChanged()
        {
            if (Alive) Health = Mathf.Clamp(Health + Mathf.Max(0f, MaxHealth - lastMaxHealth), 1f, MaxHealth);
            lastMaxHealth = MaxHealth;
        }

        public void Notice(string text, Color color) => Noticed?.Invoke(text, color);

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || Time.timeScale <= 0f) return;
            PlayerCommand command = Alive && Commands != null ? Commands.Read() : new PlayerCommand { Yaw = transform.eulerAngles.y };

            // 向きは受け取った値をそのまま使う(なめらかにしない)
            transform.rotation = Quaternion.Euler(0f, command.Yaw, 0f);
            TickStatus(dt);
            Move(command, dt);
            UseItems(command, dt);
            if (Alive && Loadout.Scavenge(dt)) Notice("落ちていた弾を拾った", Gold);
            Interact(command, dt);
            Shoot(command, dt);
            UpdateView(command, dt);
        }

        void Move(in PlayerCommand command, float dt)
        {
            bool sprinting = command.Sprint && command.Move.y > 0f && !command.Aim && !command.Crouch && !Healing;
            float targetHeight = command.Crouch && Alive ? CrouchHeight : StandHeight;
            if (targetHeight > height && Physics.SphereCast(transform.position + Vector3.up * (height - 0.35f), 0.3f, Vector3.up, out _, StandHeight - height + 0.1f, Layers.EnvironmentMask))
                targetHeight = height; // 頭上がふさがっている間は立たない
            height = Mathf.MoveTowards(height, targetHeight, 5f * dt);
            body.height = height;
            body.center = Vector3.up * (height * 0.5f);

            float speed = height < 1.5f ? CrouchSpeed : aim > 0.5f || Healing ? AimSpeed : sprinting ? SprintSpeed : WalkSpeed;
            speed *= Weapon.moveScale * (1f + Loadout.Stats[Stat.MoveSpeed]) * (Chilled ? 0.65f : 1f);
            Vector3 wish = transform.rotation * Vector3.ClampMagnitude(new Vector3(command.Move.x, 0f, command.Move.y), 1f) * speed;
            var flat = new Vector3(velocity.x, 0f, velocity.z);
            flat = Vector3.MoveTowards(flat, wish, (Grounded ? 70f : 18f) * dt);

            Dodge(command, dt);
            if (dodgeLeft > 0f) flat = dodgeDirection * DodgeSpeed;
            velocity = new Vector3(flat.x, velocity.y, flat.z);

            if (Grounded && velocity.y < 0f) velocity.y = -2f;
            if (Grounded && command.Jump && Alive) { velocity.y = JumpSpeed; Sound.Play2D(Sound.Step, 0.5f); }
            velocity.y -= Gravity * dt;

            var flags = body.Move((velocity + knockback) * dt);
            Grounded = (flags & CollisionFlags.Below) != 0;
            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;
            knockback = Vector3.Lerp(knockback, Vector3.zero, 1f - Mathf.Exp(-5f * dt));

            float before = bob;
            if (Grounded && dodgeLeft <= 0f) bob += flat.magnitude * dt * 0.42f;
            if (Mathf.FloorToInt(before) != Mathf.FloorToInt(bob)) Sound.Play2D(Sound.Step, height < 1.5f ? 0.1f : sprinting ? 0.35f : 0.2f);
        }

        /// <summary>素早く動いて攻撃を抜ける。視点の向きは変えない。</summary>
        void Dodge(in PlayerCommand command, float dt)
        {
            dodgeLeft -= dt;
            safeLeft -= dt;
            afterDodge -= dt;
            if (Dodges < MaxDodges && !Shocked && (dodgeRefill -= dt) <= 0f) { Dodges++; dodgeRefill = DodgeRefill; }
            if (!command.Dodge || !Alive || Dodges <= 0 || dodgeLeft > 0f || Shocked) return;
            if (Dodges == MaxDodges) dodgeRefill = DodgeRefill;
            Dodges--;
            var wish = new Vector3(command.Move.x, 0f, command.Move.y);
            dodgeDirection = transform.rotation * (wish.sqrMagnitude > 0.01f ? wish.normalized : Vector3.back);
            dodgeLeft = DodgeSeconds;
            safeLeft = Mathf.Max(safeLeft, SafeSeconds);
            afterDodge = 3f;
            healLeft = 0f;
            knockback = Vector3.zero;
            Sound.Play2D(Sound.Dodge, 0.5f);
        }

        void TickStatus(float dt)
        {
            burnLeft -= dt;
            chillLeft -= dt;
            shockLeft -= dt;
            if (burnLeft <= 0f || !Alive || (burnTick -= dt) > 0f) return;
            burnTick = 0.5f;
            Drain(MaxHealth * 0.013f * Difficulty.Current.AttackScale);
        }

        void UseItems(in PlayerCommand command, float dt)
        {
            // 強化を選ぶ間も戦いは止まらない(協力プレイで時間を止められないため)
            if (command.Number > 0)
            {
                var offer = Loadout.Offer;
                if (offer == null) SelectWeapon(command.Number - 1);
                else if (Loadout.Choose(command.Number - 1))
                {
                    Notice($"強化「{offer[command.Number - 1].Name}」", Gold);
                    Sound.Play2D(Sound.LevelUp, 0.6f);
                }
            }
            if (command.Swap && swapLeft <= 0f) SelectWeapon(1 - Loadout.Active);

            if (command.Heal && !Healing && Loadout.Medkits > 0 && Health < MaxHealth) healLeft = HealSeconds;
            if (!Healing) return;
            healLeft -= dt;
            if (healLeft > 0f) return;
            healLeft = 0f;
            burnLeft = 0f;
            Loadout.UseMedkit();
            Heal(MaxHealth * HealShare);
        }

        void SelectWeapon(int slot)
        {
            if (Loadout.Select(slot)) ShowGun();
        }

        public void PickUp(WeaponItem item, Vector3 dropAt)
        {
            var old = Loadout.Equip(item);
            if (old != null) WeaponPickup.Drop(old, dropAt, false);
            ShowGun();
            Sound.Play2D(Sound.Reload, 0.6f);
        }

        void ShowGun()
        {
            gun = guns[(int)Weapon.kind];
            foreach (var g in guns) g.gameObject.SetActive(g == gun);
            gun.Dress(Held);
            muzzleFlash.transform.SetParent(gun.muzzle, false);
            swapLeft = SwapSeconds;
            aim = 0f;
        }

        void Interact(in PlayerCommand command, float dt)
        {
            var before = Focus;
            Focus = Alive ? Interactable.Nearest(this) : null;
            if (Focus != before) interactHeld = 0f;
            if (!command.Interact) { interactHeld = 0f; interactUsed = false; return; }
            if (Focus == null || interactUsed) return;
            interactHeld += dt;
            if (interactHeld < Focus.HoldSeconds) return;
            interactUsed = true;
            interactHeld = 0f;
            Focus.Use(this);
        }

        void Shoot(in PlayerCommand command, float dt)
        {
            Ammo.Tick(dt);
            recoil.Tick(dt);
            swapLeft -= dt;
            bool canAct = Alive && !Healing && swapLeft <= 0f;
            aim = Mathf.MoveTowards(aim, command.Aim && canAct && !Ammo.Reloading ? 1f : 0f, dt * 7f);

            float moving = new Vector2(velocity.x, velocity.z).magnitude / WalkSpeed;
            Spread = Mathf.Lerp(Weapon.hipSpread * (1f + 0.5f * moving) * (Grounded ? 1f : 1.8f), Weapon.aimSpread, aim);

            if (canAct && command.Reload && Ammo.TryReload()) Sound.Play2D(Sound.Reload, 0.6f);
            bool held = triggerHeld;
            triggerHeld = command.Fire;
            if (!command.Fire) emptyClicked = false;
            if (!canAct || !command.Fire || dodgeLeft > 0f) return;

            if (Weapon.automatic || !held || Ammo.Magazine == 0)
            {
                if (Ammo.TryFire()) { FireOnce(command); return; }
                if (!Weapon.automatic && Ammo.Magazine > 0) triggerHeld = false; // 少し早く押したときも、次の弾を出す
            }
            if (Ammo.Magazine == 0 && !Ammo.Reloading && !emptyClicked)
            {
                emptyClicked = true;
                if (Ammo.TryReload()) Sound.Play2D(Sound.Reload, 0.6f);
                else Sound.Play2D(Sound.Click, 0.6f);
            }
        }

        float ShotDamage()
        {
            var stats = Loadout.Stats;
            float bonus = 1f + stats[Stat.Damage];
            if (Health <= MaxHealth * 0.5f) bonus += stats[Stat.LowHealthDamage];
            if (afterDodge > 0f) bonus += stats[Stat.AfterDodgeDamage];
            return Held.Damage * Loadout.LevelDamage * bonus;
        }

        void FireOnce(in PlayerCommand command)
        {
            PlaceView(command);
            Physics.SyncTransforms();
            float damage = ShotDamage(), dealt = 0f;
            bool weak = false, killed = false;
            Vector3 origin = Eye, struck = default;
            for (int i = 0; i < Weapon.pellets; i++)
            {
                Vector2 scatter = UnityEngine.Random.insideUnitCircle * Spread;
                Vector3 direction = view.transform.rotation * Quaternion.Euler(scatter.y, scatter.x, 0f) * Vector3.forward;
                Vector3 end = origin + direction * Weapon.range;
                if (Physics.Raycast(origin, direction, out var hit, Weapon.range, Layers.ShotMask))
                {
                    end = hit.point;
                    if (hit.collider.TryGetComponent(out Hitbox box) && box.Owner != null)
                    {
                        var result = HitPart(box, hit.point, direction, damage, ref dealt);
                        Fx.Burst(hit.point, hit.normal, result.Weak ? FxKind.Core : FxKind.Spark, (result.Weak ? 14 : 7) / (Weapon.pellets > 1 ? 2 : 1));
                        if (result.Dealt > 0f) { weak |= result.Weak; killed |= result.Killed; struck = hit.point; }
                    }
                    else Fx.Burst(hit.point, hit.normal, FxKind.Dust, Weapon.pellets > 1 ? 2 : 6);
                }
                Fx.Tracer(gun.muzzle.position, end);
            }
            if (dealt > 0f) HitEnemy?.Invoke(new DamageResult(dealt, weak, killed), struck);
            // 連射の遅い銃でも、時間あたりの回復量が同じになるようにする
            if (weak) Heal(Loadout.Stats[Stat.LifeOnWeak] * Mathf.Min(6f, 600f / Weapon.roundsPerMinute));

            Sound.Play2D(Weapon.kind switch { WeaponKind.Shotgun => Sound.Boom, WeaponKind.Marksman => Sound.Crack, _ => Sound.Shot }, 0.5f);
            Noise.Make(transform.position, Weapon.noiseRadius);
            recoil.Kick(Weapon.recoil * Mathf.Lerp(1f, 0.75f, aim), UnityEngine.Random.Range(-0.3f, 0.3f) * Weapon.recoil);
            gunKick = 1f;
            flash = 0.04f;
        }

        DamageResult HitPart(Hitbox box, Vector3 point, Vector3 direction, float damage, ref float dealt)
        {
            var stats = Loadout.Stats;
            if (box.zone == HitZone.Core) damage *= 1f + stats[Stat.WeakDamage];
            var result = box.Owner.ApplyDamage(new DamageInfo(damage, point, direction, box.zone, Held.Element,
                Weapon.stagger * (1f + stats[Stat.Stagger]), Weapon.buildup * (1f + stats[Stat.Buildup]), box));
            dealt += result.Dealt;
            if (result.Dealt <= 0f || stats[Stat.Explosive] <= 0f || --hitsToBlast > 0) return result;

            hitsToBlast = 8;
            Fx.Burst(point, -direction, FxKind.Core, 30);
            Sound.Play(Sound.Explosion, point, 0.6f);
            var blast = box.Owner.ApplyDamage(new DamageInfo(stats[Stat.Explosive] * Loadout.LevelDamage, point, direction, HitZone.Flesh, stagger: 3f));
            dealt += blast.Dealt;
            return new DamageResult(result.Dealt, result.Weak, result.Killed || blast.Killed);
        }

        void PlaceView(in PlayerCommand command)
        {
            view.transform.localPosition = new Vector3(0f, height - EyeBelowTop, 0f);
            view.transform.localRotation = Quaternion.Euler(command.Pitch - recoil.Offset.y, recoil.Offset.x, 0f);
        }

        void UpdateView(in PlayerCommand command, float dt)
        {
            PlaceView(command);
            if (!Alive) view.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            // 揺れは位置だけに入れる。向きを揺らすと、狙いが勝手に動いて気持ち悪くなる
            if (shake > 0f)
            {
                view.transform.localPosition += UnityEngine.Random.insideUnitSphere * shake;
                shake = Mathf.MoveTowards(shake, 0f, dt * 0.5f);
            }
            view.fieldOfView = Mathf.Lerp(HipFov, Weapon.aimView, aim);

            flash -= dt;
            muzzleFlash.enabled = flash > 0f;
            gunKick = Mathf.MoveTowards(gunKick, 0f, dt * 11f);
            float lower = Ammo.Reloading ? Mathf.Sin(Ammo.ReloadProgress * Mathf.PI) : Healing ? 1f : Mathf.Clamp01(swapLeft / SwapSeconds);
            var sway = new Vector3(Mathf.Sin(bob * Mathf.PI) * 0.012f, -Mathf.Abs(Mathf.Cos(bob * Mathf.PI)) * 0.012f, 0f) * (1f - aim);
            // 構えたときは、照星の光がちょうど画面の中心に来る位置へ動かす
            var hand = gun.transform;
            var aimed = new Vector3(-gun.sight.localPosition.x * hand.localScale.x, -gun.sight.localPosition.y * hand.localScale.y, gunRest.z - 0.08f);
            hand.localPosition = Vector3.Lerp(gunRest, aimed, aim) + sway + new Vector3(0f, -0.2f * lower, -0.05f * gunKick);
            hand.localRotation = Quaternion.Euler(35f * lower - 1.5f * gunKick * (1f - aim), 0f, 12f * lower);
            hand.gameObject.SetActive(Alive);
        }

        // ---- 体力 ----

        public void Heal(float amount) { if (Alive) Health = Mathf.Min(MaxHealth, Health + amount); }

        /// <summary>敵の攻撃を受ける。回避中は当たらない。</summary>
        /// <param name="unavoidable">物陰に隠れるしかない攻撃</param>
        public bool TakeHit(float damage, Vector3 push, Element element, bool unavoidable = false)
        {
            if (!Alive || (safeLeft > 0f && !unavoidable)) return false;
            switch (element)
            {
                case Element.Fire: burnLeft = 3f; break;
                case Element.Frost: chillLeft = 2.5f; break;
                case Element.Shock: shockLeft = 1.5f; break;
            }
            ApplyDamage(new DamageInfo(damage * Difficulty.Current.AttackScale, Chest, push.normalized));
            Push(push);
            return true;
        }

        /// <summary>燃焼・溜まり・嵐のように、少しずつ減るダメージ。回避では防げない。</summary>
        public void Drain(float amount)
        {
            if (!Alive) return;
            Health = Mathf.Max(0f, Health - amount);
            if (Health <= 0f) Fall();
        }

        public DamageResult ApplyDamage(in DamageInfo info)
        {
            if (!Alive) return default;
            float dealt = Mathf.Min(Health, info.Amount * (1f - Mathf.Min(0.6f, Loadout.Stats[Stat.Guard])));
            Health -= dealt;
            healLeft = 0f;
            Sound.Play2D(Sound.Hurt, 0.8f);
            Hurt?.Invoke(info.Direction);
            if (Health <= 0f) Fall();
            return new DamageResult(dealt, false, !Alive);
        }

        void Fall()
        {
            if (Loadout.UseRevive())
            {
                Health = MaxHealth * 0.6f;
                safeLeft = 2f;
                Notice("不屈 ― もう一度立ち上がった", Gold);
                Sound.Play2D(Sound.LevelUp, 0.7f);
                return;
            }
            Health = 0f;
            Ammo.CancelReload();
            Died?.Invoke();
        }

        public void Respawn(Vector3 position)
        {
            body.enabled = false;
            transform.position = position;
            body.enabled = true;
            velocity = knockback = Vector3.zero;
            burnLeft = chillLeft = shockLeft = 0f;
            Health = lastMaxHealth = MaxHealth;
            safeLeft = 2f;
            Dodges = MaxDodges;
            Loadout.RefillMedkits();
        }

        // ---- 敵から使う ----

        public void Push(Vector3 push)
        {
            knockback += new Vector3(push.x, 0f, push.z);
            if (push.y > 0f) { velocity.y = push.y; Grounded = false; }
        }

        /// <summary>敵と重なったときの、わずかな押し出し。</summary>
        public void Nudge(Vector3 offset) => body.Move(offset);

        /// <summary>線分が、体から distance 以内を通るか。</summary>
        public bool Near(Vector3 from, Vector3 to, float distance)
        {
            Vector3 along = to - from;
            float t = along.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(Chest - from, along) / along.sqrMagnitude) : 0f;
            Vector3 point = from + along * t, feet = transform.position;
            var axis = new Vector3(feet.x, Mathf.Clamp(point.y, feet.y + 0.3f, feet.y + height - 0.3f), feet.z);
            return (point - axis).magnitude < distance + body.radius;
        }

        /// <summary>高さ y の水平な光線に触れる体勢か。しゃがめば下をくぐれる。</summary>
        public bool ReachesHeight(float y) => transform.position.y < y && transform.position.y + height > y;

        public static void ShakeAll(Vector3 center, float amount)
        {
            foreach (var player in All)
            {
                float near = 1f - Mathf.Clamp01(Vector3.Distance(center, player.transform.position) / 22f);
                player.shake = Mathf.Max(player.shake, amount * near);
            }
        }
    }
}
