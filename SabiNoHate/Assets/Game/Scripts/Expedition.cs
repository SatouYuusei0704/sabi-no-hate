using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace SabiNoHate
{
    /// <summary>
    /// 1回の遠征の進行。守護者の配置、嵐、補給物資、最後の主、倒れたときの再開を受け持つ。
    /// 敵の種類・属性・箱の場所は毎回変わる。
    /// </summary>
    public sealed class Expedition : MonoBehaviour
    {
        const float RespawnSeconds = 3.5f, SupplyAt = 120f;
        static Expedition current;
        public static Expedition Current => current != null ? current : current = FindFirstObjectByType<Expedition>();

        [SerializeField] Transform[] sites;
        [SerializeField] Chest[] siteChests; // sites と同じ順
        [SerializeField] Chest[] chests;
        [SerializeField] Camp[] camps;
        [SerializeField] Transform[] supplyPoints;
        [SerializeField] Vector2 mapCenter;
        [SerializeField] float mapHalf = 80f;

        readonly List<Enemy> guardians = new();
        PlayerCharacter fallen;
        Vector3 fallenAt;
        Transform stormWall;
        float respawnLeft, stormTick;

        /// <summary>地図に表示する範囲の中心と、その半分の幅。</summary>
        public Vector2 MapCenter => mapCenter;
        public float MapHalf => mapHalf;
        public StormPlan Storm { get; private set; }
        public float Time { get; private set; }
        public bool KingStage { get; private set; }
        public Enemy King { get; private set; }
        public Element KingElement { get; private set; }
        public int Slain { get; private set; }
        public int Falls { get; private set; }
        /// <summary>戦利品の良さ。守護者を倒すほど上がる。</summary>
        public float Luck => 0.3f * Slain + Difficulty.Current.LuckBonus;
        public float RespawnLeft => fallen != null ? respawnLeft : 0f;
        public Chest Supply { get; private set; }
        public IReadOnlyList<Enemy> Guardians => guardians;
        public IReadOnlyList<Chest> Chests => chests;
        public IReadOnlyList<Chest> SiteChests => siteChests;
        public IReadOnlyList<Camp> Camps => camps;
        public (Vector2 center, float radius) Safe => Storm.At(Time);

        public event Action<string, string> Announced;
        public event Action Won, Lost;

        void Awake()
        {
            current = this;
            KingElement = Pick(Elements.Real);
            // 1回目の嵐は、どれかの拠点の方へ寄せて残す。どこが残るかは毎回変わる
            Vector3 toward = Pick(sites).position;
            Storm = new StormPlan(new Vector2(toward.x, toward.z).normalized * 24f, mapCenter);
        }

        void Start()
        {
            foreach (var player in PlayerCharacter.All) player.Died += () => OnPlayerDied(player);

            var kinds = new List<Enemy>(Catalog.Current.Guardians);
            while (kinds.Count < sites.Length) kinds.Add(Pick(Catalog.Current.Guardians));
            for (int i = 0; i < sites.Length; i++)
            {
                int pick = Random.Range(0, kinds.Count);
                SpawnGuardian(kinds[pick], i);
                kinds.RemoveAt(pick);
            }
            // 小さい箱は、毎回いくつかが無くなる
            foreach (var chest in chests) if (Random.value < 0.25f) chest.gameObject.SetActive(false);

            stormWall = Shapes.Spawn("嵐の壁", Shapes.Ring, Shapes.Paint(new Color(0.62f, 0.2f, 0.08f, 0.5f), false), Vector3.zero, Vector3.one);
            MoveStorm();
        }

        void SpawnGuardian(Enemy prefab, int site)
        {
            var enemy = Instantiate(prefab, sites[site].position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            enemy.Setup(Pick(Elements.Real), 0);
            siteChests[site].Locked = true;
            guardians.Add(enemy);
            enemy.Died += e => OnGuardianDied(e, site);
        }

        void Update()
        {
            float dt = UnityEngine.Time.deltaTime;
            if (dt <= 0f || UnityEngine.Time.timeScale <= 0f) return;
            float before = Time;
            Time += dt;
            MoveStorm();
            HurtOutside(dt);

            if (Crossed(before, StormPlan.FirstAt)) Announce("錆の嵐が動き出した", "地図の白い円の中へ急げ");
            if (Crossed(before, StormPlan.SecondAt)) Announce("最後の嵐が迫っている", "主との戦いに備えろ");
            if (Crossed(before, SupplyAt) && Supply == null && !KingStage) DropSupply();
            if (Time >= StormPlan.SecondEnd && !KingStage) BeginKing();

            if (fallen == null || (respawnLeft -= dt) > 0f) return;
            if (!fallen.Alive) Respawn(fallen);
            fallen = null;
        }

        bool Crossed(float before, float at) => before < at && Time >= at && !KingStage;
        void Announce(string title, string details) { Announced?.Invoke(title, details); Sound.Play2D(Sound.Bell, 0.6f); }

        // ---- 嵐 ----

        void MoveStorm()
        {
            var (center, radius) = Safe;
            stormWall.position = new Vector3(center.x, -1f, center.y);
            stormWall.localScale = new Vector3(radius, 34f, radius);
        }

        public bool Outside(Vector3 at)
        {
            var (center, radius) = Safe;
            return (new Vector2(at.x, at.z) - center).magnitude > radius;
        }

        void HurtOutside(float dt)
        {
            if ((stormTick -= dt) > 0f) return;
            stormTick = 0.5f;
            foreach (var player in PlayerCharacter.All)
                if (player.Alive && Outside(player.transform.position)) player.Drain(player.MaxHealth * (Time < StormPlan.SecondAt && !KingStage ? 0.02f : 0.035f));
            for (int i = guardians.Count - 1; i >= 0; i--)
            {
                var e = guardians[i];
                if (!e.Alive || e.Brain.State != EnemyState.Idle || !Outside(e.transform.position)) continue;
                e.Vanish();
                guardians.RemoveAt(i);
            }
        }

        // ---- 守護者と報酬 ----

        void OnGuardianDied(Enemy enemy, int site)
        {
            Slain++;
            guardians.Remove(enemy);
            siteChests[site].Locked = false;
            Vector3 at = enemy.transform.position;
            ScrapPickup.Burst(at + Vector3.up, enemy.Definition.scrap);
            DropWeapon(at, Rarity.Fine, 0.25f);
            foreach (var player in PlayerCharacter.All)
            {
                player.Loadout.AddOffer(Power.Offer(player.Loadout.Powers, () => Random.value));
                player.Loadout.AddMedkit();
                player.Loadout.AddAmmo(2f);
            }
            // 残りの守護者は、その分だけ強くなる。戦っている途中の相手は変えない
            foreach (var e in guardians) if (e.Alive && e.Brain.State == EnemyState.Idle && e.HealthRatio >= 1f) e.Setup(e.Element, Slain);
            Announce("守護者を討伐した", guardians.Count > 0 ? $"残り {guardians.Count} 体 ― 大きな箱の鍵が開いた" : "鐘を鳴らせば、主を呼び出せる");
        }

        void DropWeapon(Vector3 at, Rarity minimum, float bonus)
        {
            Vector2 side = Random.insideUnitCircle.normalized * 2.5f;
            WeaponPickup.Drop(LootRoller.RollWeapon(Catalog.Current.Weapons, Luck + bonus, minimum, () => Random.value), at + Vector3.up * 0.5f, true, new Vector3(side.x, 0f, side.y));
        }

        void DropSupply()
        {
            var (center, radius) = Storm.Next(Time);
            var choices = Array.FindAll(supplyPoints, p => (new Vector2(p.position.x, p.position.z) - center).magnitude < radius - 4f);
            var point = Pick(choices.Length > 0 ? choices : supplyPoints);
            Supply = Instantiate(Catalog.Current.SupplyChest, point.position, point.rotation);
            Supply.Minimum = Rarity.Rare;
            Shapes.Spawn("補給物資の光", Shapes.Ring, Shapes.Paint(new Color(1f, 0.8f, 0.3f, 0.35f), false), point.position, new Vector3(0.5f, 40f, 0.5f), Supply.transform);
            Announce("補給物資が落ちてきた", "光の柱が目印。希少以上の武器が入っている");
        }

        // ---- 主 ----

        /// <summary>嵐が閉じたときか、鐘を鳴らしたときに始まる。</summary>
        public void BeginKing()
        {
            if (KingStage) return;
            KingStage = true;
            Storm.Hurry(Time);
            foreach (var e in guardians) if (e != null && e.Alive) e.Vanish();
            guardians.Clear();

            // プレイヤーの正面にいきなり出ないように、離れた側へ出す
            Vector3 away = PlayerCharacter.All.Count > 0 ? -PlayerCharacter.All[0].transform.position : Vector3.forward;
            away.y = 0f;
            Vector3 at = (away.sqrMagnitude > 1f ? away.normalized : Vector3.forward) * 13f;
            if (NavMesh.SamplePosition(at, out var spot, 8f, NavMesh.AllAreas)) at = spot.position;
            King = Instantiate(Catalog.Current.King, at, Quaternion.LookRotation(-at));
            King.Setup(KingElement, 0);
            King.Died += _ => Won?.Invoke();
            Announce($"{King.Definition.displayName} が現れた", $"弱点は {Elements.Name(King.Weakness)}");
        }

        // ---- 倒れたとき ----

        void OnPlayerDied(PlayerCharacter player)
        {
            Falls++;
            if (KingStage) { Lost?.Invoke(); return; }
            fallen = player;
            fallenAt = player.transform.position;
            respawnLeft = RespawnSeconds;
        }

        void Respawn(PlayerCharacter player)
        {
            if (KingStage) { Lost?.Invoke(); return; } // 待っている間に主が現れた
            int lost = player.Loadout.Fall();
            ScrapPickup.DropLost(fallenAt, lost);
            Camp best = null;
            foreach (var camp in camps)
            {
                if (Outside(camp.transform.position)) continue;
                if (best == null || (camp.transform.position - fallenAt).sqrMagnitude < (best.transform.position - fallenAt).sqrMagnitude) best = camp;
            }
            Vector3 at = best != null ? best.transform.position + best.transform.forward * 2f : new Vector3(0f, 0f, -6f);
            player.Respawn(at + Vector3.up * 0.05f);
            player.Notice(lost > 0 ? $"レベルが下がり、錆片 {lost} を落とした(拾い直せる)" : "レベルが下がった", new Color(0.95f, 0.4f, 0.3f));
        }

        static T Pick<T>(IReadOnlyList<T> list) => list[Random.Range(0, list.Count)];
    }
}
