using System;
using System.Collections.Generic;
using UnityEngine;

namespace SabiNoHate
{
    /// <summary>プレイヤー1人分。PlayerCommand を受け取って、移動・視点・射撃・回復を行う。</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerCharacter : MonoBehaviour, IDamageable
    {
        /// <summary>いま居るプレイヤー全員。敵はこの一覧から狙う相手を選ぶ。</summary>
        public static readonly List<PlayerCharacter> All = new();

        const float StandHeight = 1.8f, CrouchHeight = 1.2f, EyeBelowTop = 0.14f;
        const float WalkSpeed = 4.6f, SprintSpeed = 7f, CrouchSpeed = 2.4f, AimSpeed = 3f;
        const float Gravity = 20f, JumpSpeed = 6.4f;
        const float HipFov = 72f, AimFov = 52f;
        const float HealSeconds = 1.5f, HealAmount = 50f;
        public const float MaxHealth = 100f;

        [SerializeField] WeaponDefinition weapon;
        [SerializeField] Camera view;
        [SerializeField] Transform gun, sight, muzzle;
        [SerializeField] Light muzzleFlash;

        readonly Recoil recoil = new();
        CharacterController body;
        Vector3 velocity, knockback, gunRest;
        float height = StandHeight, aim, gunKick, shake, healLeft, bob, flash;
        bool emptyClicked;

        public ICommandSource Commands { get; set; }
        public WeaponDefinition Weapon => weapon;
        public WeaponState Ammo { get; private set; }
        public float Health { get; private set; } = MaxHealth;
        public int Medkits { get; private set; } = 3;
        public bool Alive => Health > 0f;
        public bool Grounded { get; private set; }
        public bool Healing => healLeft > 0f;
        public float HealProgress => Healing ? 1f - healLeft / HealSeconds : 0f;
        public float AimAmount => aim;
        public float Spread { get; private set; }
        public Camera View => view;
        public Vector3 Eye => view.transform.position;
        public Vector3 Chest => transform.position + Vector3.up * (height * 0.65f);

        /// <summary>構えて拡大しているぶん、視点の動きも同じ割合で細かくする。</summary>
        public float LookScale => Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(HipFov * 0.5f * Mathf.Deg2Rad);

        public event Action<DamageResult> HitEnemy;
        /// <summary>攻撃を受けた。引数は押された向き。</summary>
        public event Action<Vector3> Hurt;
        public event Action Died;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            Commands = GetComponent<ICommandSource>();
            Ammo = new WeaponState(weapon.magazine, weapon.reserve, weapon.roundsPerMinute, weapon.reloadSeconds);
            gunRest = gun.localPosition;
            muzzleFlash.enabled = false;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || Time.timeScale <= 0f) return;
            PlayerCommand command = Alive && Commands != null ? Commands.Read() : new PlayerCommand { Yaw = transform.eulerAngles.y };

            // 向きは受け取った値をそのまま使う(なめらかにしない)
            transform.rotation = Quaternion.Euler(0f, command.Yaw, 0f);
            Move(command, dt);
            UseItems(command, dt);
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
            Vector3 wish = transform.rotation * Vector3.ClampMagnitude(new Vector3(command.Move.x, 0f, command.Move.y), 1f) * speed;
            var flat = new Vector3(velocity.x, 0f, velocity.z);
            flat = Vector3.MoveTowards(flat, wish, (Grounded ? 70f : 18f) * dt);
            velocity = new Vector3(flat.x, velocity.y, flat.z);

            if (Grounded && velocity.y < 0f) velocity.y = -2f;
            if (Grounded && command.Jump && Alive) { velocity.y = JumpSpeed; Sound.Play2D(Sound.Step, 0.5f); }
            velocity.y -= Gravity * dt;

            var flags = body.Move((velocity + knockback) * dt);
            Grounded = (flags & CollisionFlags.Below) != 0;
            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;
            knockback = Vector3.Lerp(knockback, Vector3.zero, 1f - Mathf.Exp(-5f * dt));

            float before = bob;
            if (Grounded) bob += flat.magnitude * dt * 0.42f;
            if (Mathf.FloorToInt(before) != Mathf.FloorToInt(bob)) Sound.Play2D(Sound.Step, height < 1.5f ? 0.1f : sprinting ? 0.35f : 0.2f);
        }

        void UseItems(in PlayerCommand command, float dt)
        {
            if (command.Heal && !Healing && Medkits > 0 && Health < MaxHealth) healLeft = HealSeconds;
            if (!Healing) return;
            healLeft -= dt;
            if (healLeft > 0f) return;
            healLeft = 0f;
            Medkits--;
            Health = Mathf.Min(MaxHealth, Health + HealAmount);
        }

        void Shoot(in PlayerCommand command, float dt)
        {
            Ammo.Tick(dt);
            recoil.Tick(dt);
            bool canAct = Alive && !Healing;
            aim = Mathf.MoveTowards(aim, command.Aim && canAct && !Ammo.Reloading ? 1f : 0f, dt * 7f);

            float moving = new Vector2(velocity.x, velocity.z).magnitude / WalkSpeed;
            Spread = Mathf.Lerp(weapon.hipSpread * (1f + 0.5f * moving) * (Grounded ? 1f : 1.8f), weapon.aimSpread, aim);

            if (canAct && command.Reload && Ammo.TryReload()) Sound.Play2D(Sound.Reload, 0.6f);
            if (!command.Fire) emptyClicked = false;
            if (!canAct || !command.Fire) return;

            if (Ammo.TryFire()) FireOnce(command);
            else if (Ammo.Magazine == 0 && !Ammo.Reloading && !emptyClicked)
            {
                emptyClicked = true;
                if (Ammo.TryReload()) Sound.Play2D(Sound.Reload, 0.6f);
                else Sound.Play2D(Sound.Click, 0.6f);
            }
        }

        void FireOnce(in PlayerCommand command)
        {
            PlaceView(command);
            Vector2 scatter = UnityEngine.Random.insideUnitCircle * Spread;
            Vector3 origin = Eye;
            Vector3 direction = view.transform.rotation * Quaternion.Euler(scatter.y, scatter.x, 0f) * Vector3.forward;

            Physics.SyncTransforms();
            Vector3 end = origin + direction * weapon.range;
            if (Physics.Raycast(origin, direction, out var hit, weapon.range, Layers.ShotMask))
            {
                end = hit.point;
                if (hit.collider.TryGetComponent(out Hitbox box) && box.Owner != null)
                {
                    var result = box.Owner.ApplyDamage(new DamageInfo(weapon.damage, hit.point, direction, box.zone));
                    Fx.Burst(hit.point, hit.normal, result.Weak ? FxKind.Core : FxKind.Spark, result.Weak ? 14 : 7);
                    if (result.Dealt > 0f) HitEnemy?.Invoke(result);
                }
                else Fx.Burst(hit.point, hit.normal, FxKind.Dust, 6);
            }

            Fx.Tracer(muzzle.position, end);
            Sound.Play2D(Sound.Shot, 0.5f);
            Noise.Make(transform.position, weapon.noiseRadius);
            recoil.Kick(weapon.recoil * Mathf.Lerp(1f, 0.75f, aim), UnityEngine.Random.Range(-0.3f, 0.3f) * weapon.recoil);
            gunKick = 1f;
            flash = 0.04f;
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
            view.fieldOfView = Mathf.Lerp(HipFov, AimFov, aim);

            flash -= dt;
            muzzleFlash.enabled = flash > 0f;
            gunKick = Mathf.MoveTowards(gunKick, 0f, dt * 11f);
            float lower = Ammo.Reloading ? Mathf.Sin(Ammo.ReloadProgress * Mathf.PI) : Healing ? 1f : 0f;
            var sway = new Vector3(Mathf.Sin(bob * Mathf.PI) * 0.012f, -Mathf.Abs(Mathf.Cos(bob * Mathf.PI)) * 0.012f, 0f) * (1f - aim);
            // 構えたときは、照星の光がちょうど画面の中心に来る位置へ動かす
            var aimed = new Vector3(-sight.localPosition.x * gun.localScale.x, -sight.localPosition.y * gun.localScale.y, gunRest.z - 0.08f);
            gun.localPosition = Vector3.Lerp(gunRest, aimed, aim) + sway + new Vector3(0f, -0.2f * lower, -0.05f * gunKick);
            gun.localRotation = Quaternion.Euler(35f * lower - 1.5f * gunKick * (1f - aim), 0f, 12f * lower);
            gun.gameObject.SetActive(Alive);
        }

        public DamageResult ApplyDamage(in DamageInfo info)
        {
            if (!Alive) return default;
            float dealt = Mathf.Min(Health, info.Amount);
            Health -= dealt;
            healLeft = 0f;
            Sound.Play2D(Sound.Hurt, 0.8f);
            Hurt?.Invoke(info.Direction);
            if (Health > 0f) return new DamageResult(dealt, false, false);
            Health = 0f;
            Died?.Invoke();
            return new DamageResult(dealt, false, true);
        }

        public void Push(Vector3 push)
        {
            knockback += new Vector3(push.x, 0f, push.z);
            if (push.y > 0f) { velocity.y = push.y; Grounded = false; }
        }

        /// <summary>敵と重なったときの、わずかな押し出し。</summary>
        public void Nudge(Vector3 offset) => body.Move(offset);

        public void AddAmmo(int rounds)
        {
            Ammo.AddReserve(rounds);
            Sound.Play2D(Sound.Reload, 0.5f);
        }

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
