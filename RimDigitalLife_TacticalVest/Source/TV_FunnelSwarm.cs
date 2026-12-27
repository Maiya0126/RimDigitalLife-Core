using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 浮游炮三瓣独立编队：依次从背后炮箱飞出，各自锁定目标以青色激光连续射击，
    /// 每瓣打完后自动换目标继续攻击，全部次数用尽后返回炮箱。
    /// 纯表现与伤害结算实体，不参与寻路。
    /// </summary>
    public class TV_FunnelSwarm : ThingWithComps
    {
        private const int PulseInterval = 36;
        private const int SearchWaitTicks = 120;
        private const float SearchRadius = 10f;
        private const int BeamLifeTicks = 28;
        private const int HitLifeTicks = 28;

        private const int PhaseWaiting = 0;
        private const int PhaseFlying = 1;
        private const int PhaseAttacking = 2;
        private const int PhaseSearching = 3;
        private const int PhaseReturning = 4;
        private const int PhaseDone = 5;

        private Pawn owner;
        private float damage = 8f;
        private float armorPenetration = 12f;
        private int petalCount = 3;
        private int shotsPerPetal = 3;
        private bool launched;
        private List<PetalState> petalStates;

        private static Material beamGlowMat;
        private static Material beamMidMat;
        private static Material beamCoreMat;
        private static Material hitMat;
        private static readonly Dictionary<string, Graphic> PetalGraphicCache = new Dictionary<string, Graphic>();

        private class PetalState : IExposable
        {
            public int index;
            public int phase;
            public int delay;
            public int shotsLeft;
            public int timer;
            public int flightTicks;
            public int flightProgress;
            public int hitAge = 999;
            public Vector3 pos;
            public Vector3 flightStart;
            public Vector3 flightEnd;
            public Vector3 beamFrom;
            public Vector3 beamTo;
            public Vector3 hitPos;
            public int beamAge = 999;
            public Thing target;

            public void ExposeData()
            {
                Scribe_Values.Look(ref index, "index");
                Scribe_Values.Look(ref phase, "phase");
                Scribe_Values.Look(ref delay, "delay");
                Scribe_Values.Look(ref shotsLeft, "shotsLeft");
                Scribe_Values.Look(ref timer, "timer");
                Scribe_Values.Look(ref flightTicks, "flightTicks");
                Scribe_Values.Look(ref flightProgress, "flightProgress");
                Scribe_Values.Look(ref pos, "pos");
                Scribe_Values.Look(ref flightStart, "flightStart");
                Scribe_Values.Look(ref flightEnd, "flightEnd");
                Scribe_Values.Look(ref beamFrom, "beamFrom");
                Scribe_Values.Look(ref beamTo, "beamTo");
                Scribe_Values.Look(ref hitPos, "hitPos");
                Scribe_Values.Look(ref beamAge, "beamAge", 999);
                Scribe_Values.Look(ref hitAge, "hitAge", 999);
                Scribe_References.Look(ref target, "target");
            }
        }

        public void Launch(Pawn shooter, Thing victim, float dmg, float armorPen, int petals, int shotsEach)
        {
            owner = shooter;
            damage = dmg;
            armorPenetration = armorPen;
            petalCount = petals > 0 ? petals : 3;
            shotsPerPetal = shotsEach > 0 ? shotsEach : 3;
            launched = true;
            petalStates = new List<PetalState>();
            Vector3 boxPos = TV_GearSlotLayer.GetFunnelBoxPos(shooter);
            for (int i = 0; i < petalCount; i++)
            {
                PetalState state = new PetalState();
                state.index = i;
                state.phase = PhaseWaiting;
                state.delay = 6 + i * 7;
                state.shotsLeft = shotsPerPetal;
                state.timer = 0;
                state.pos = boxPos + new Vector3((i - (petalCount - 1) * 0.5f) * 0.12f, 0f, 0f);
                state.target = victim;
                state.beamAge = 999;
                state.hitAge = 999;
                petalStates.Add(state);
            }
        }

        public bool OwnedBy(Pawn pawn)
        {
            return pawn != null && owner == pawn;
        }

        /// <summary>小人离开地图时只回收仍在旧地图上的浮游炮实体，装备本体保留在身上。</summary>
        public static void DismissFor(Pawn pawn)
        {
            if (pawn == null || pawn.Map == null) return;
            List<Thing> active = pawn.Map.listerThings.ThingsOfDef(TVDefOf.TV_FunnelSwarm);
            if (active == null) return;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                TV_FunnelSwarm swarm = active[i] as TV_FunnelSwarm;
                if (swarm != null && swarm.OwnedBy(pawn)) swarm.Destroy(DestroyMode.Vanish);
            }
        }

        private bool OwnerValid
        {
            get
            {
                if (owner == null || !owner.Spawned || owner.Dead || owner.Downed) return false;
                if (Map == null || owner.Map != Map) return false;
                if (owner.health == null || owner.health.hediffSet == null) return false;
                return owner.health.hediffSet.GetFirstHediffOfDef(TVDefOf.TV_Hediff_RailPistol) != null;
            }
        }

        public override Vector3 DrawPos
        {
            get
            {
                if (!launched || petalStates == null || petalStates.Count == 0) return base.DrawPos;
                Vector3 sum = Vector3.zero;
                int count = 0;
                Vector3 targetPos = Vector3.zero;
                int targetCount = 0;
                for (int i = 0; i < petalStates.Count; i++)
                {
                    PetalState state = petalStates[i];
                    if (state.phase == PhaseDone) continue;
                    sum += state.pos;
                    count++;
                    if (state.phase == PhaseAttacking || state.phase == PhaseFlying || state.phase == PhaseSearching)
                    {
                        targetPos += state.pos;
                        targetCount++;
                    }
                }
                if (targetCount > 0) return targetPos / targetCount;
                if (count > 0) return sum / count;
                return owner != null ? owner.DrawPos : base.DrawPos;
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if (!launched || !Spawned) return;
            if (!OwnerValid)
            {
                Destroy(DestroyMode.Vanish);
                return;
            }
            if (petalStates == null || petalStates.Count == 0)
            {
                Destroy(DestroyMode.Vanish);
                return;
            }

            bool anyActive = false;
            for (int i = 0; i < petalStates.Count; i++)
            {
                PetalState state = petalStates[i];
                if (state.beamAge < 999) state.beamAge++;
                if (state.hitAge < 999) state.hitAge++;
                TickPetal(state);
                if (state.phase != PhaseDone) anyActive = true;
            }
            if (!anyActive) Destroy(DestroyMode.Vanish);
        }

        private void TickPetal(PetalState state)
        {
            Vector3 boxPos = TV_GearSlotLayer.GetFunnelBoxPos(owner);
            switch (state.phase)
            {
                case PhaseWaiting:
                    state.pos = boxPos + new Vector3((state.index - (petalCount - 1) * 0.5f) * 0.12f, 0f, 0f);
                    state.delay--;
                    if (state.delay <= 0)
                    {
                        if (TargetValid(state.target)) BeginFlightToTarget(state, state.target);
                        else BeginSearch(state, 0);
                    }
                    break;

                case PhaseFlying:
                    if (!TargetValid(state.target))
                    {
                        if (state.shotsLeft > 0) BeginSearch(state, 0);
                        else BeginReturn(state, boxPos);
                        break;
                    }
                    state.flightProgress++;
                    float raw = state.flightTicks > 0 ? Mathf.Clamp01((float)state.flightProgress / state.flightTicks) : 1f;
                    // 平滑起停，避免弹出与急停
                    float t = raw * raw * (3f - 2f * raw);
                    Vector3 end = GetAttackPos(state.target, state.index);
                    state.pos = Vector3.Lerp(state.flightStart, end, t);
                    state.pos.y += Mathf.Sin(raw * Mathf.PI) * 0.34f;
                    if (raw >= 1f)
                    {
                        state.phase = PhaseAttacking;
                        state.timer = 6 + state.index * 3;
                    }
                    break;

                case PhaseAttacking:
                    if (!TargetValid(state.target))
                    {
                        if (state.shotsLeft > 0) BeginSearch(state, 0);
                        else BeginReturn(state, boxPos);
                        break;
                    }
                    Vector3 holdPos = GetAttackPos(state.target, state.index);
                    state.pos = Vector3.Lerp(state.pos, holdPos, 0.25f);
                    if (state.timer > 0)
                    {
                        state.timer--;
                        break;
                    }
                    FireLaser(state, state.target);
                    state.shotsLeft--;
                    if (state.shotsLeft > 0)
                    {
                        state.timer = PulseInterval;
                    }
                    else
                    {
                        BeginReturn(state, boxPos);
                    }
                    break;

                case PhaseSearching:
                    if (state.timer <= 0) state.timer = SearchWaitTicks;
                    state.timer--;
                    state.pos += new Vector3(0f, Mathf.Sin((GenTicks.TicksAbs + state.index * 37) * 0.08f) * 0.002f, 0f);
                    if (state.timer % 24 == 0)
                    {
                        Thing next = FindNextTarget(state.pos);
                        if (next != null)
                        {
                            BeginFlightToTarget(state, next);
                            break;
                        }
                    }
                    if (state.timer <= 0) BeginReturn(state, boxPos);
                    break;

                case PhaseReturning:
                    float dist = Vector3.Distance(state.pos, boxPos);
                    state.pos = Vector3.MoveTowards(state.pos, boxPos, 0.10f);
                    state.timer++;
                    if (dist <= 0.14f || state.timer > 260)
                    {
                        state.phase = PhaseDone;
                    }
                    break;
            }
        }

        private bool TargetValid(Thing t)
        {
            return t != null && t.Spawned && !t.Destroyed && Map != null && t.Map == Map;
        }

        private void BeginFlightToTarget(PetalState state, Thing victim)
        {
            state.target = victim;
            state.flightStart = state.pos;
            state.flightEnd = GetAttackPos(victim, state.index);
            float distance = Vector3.Distance(state.flightStart, state.flightEnd);
            state.flightTicks = Mathf.Clamp(Mathf.RoundToInt(distance * 8f), 36, 220);
            state.flightProgress = 0;
            state.phase = PhaseFlying;
        }

        private void BeginSearch(PetalState state, int delayTicks)
        {
            state.phase = PhaseSearching;
            state.timer = Mathf.Max(1, SearchWaitTicks - delayTicks);
            state.target = null;
            Thing next = FindNextTarget(state.pos);
            if (next != null) BeginFlightToTarget(state, next);
        }

        private void BeginReturn(PetalState state, Vector3 boxPos)
        {
            state.phase = PhaseReturning;
            state.timer = 0;
            state.target = null;
            state.flightStart = state.pos;
            state.flightEnd = boxPos;
        }

        /// <summary>攻击悬停位：在目标朝佩戴者一侧约 3.1 格处扇形排开，保持中远距离射击。</summary>
        private Vector3 GetAttackPos(Thing victim, int index)
        {
            if (victim == null) return Vector3.zero;
            Vector3 victimPos = victim.DrawPos;
            Vector3 baseDir = new Vector3(0f, 0f, 1f);
            if (owner != null)
            {
                Vector3 toOwner = owner.DrawPos - victimPos;
                toOwner.y = 0f;
                if (toOwner.sqrMagnitude > 0.01f) baseDir = toOwner.normalized;
            }
            float span = Mathf.Deg2Rad * 26f;
            float offset = petalCount > 1 ? ((index / (float)(petalCount - 1)) - 0.5f) * 2f * span : 0f;
            float yaw = Mathf.Atan2(baseDir.x, baseDir.z) + offset;
            Vector3 dir = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            const float standoff = 3.1f;
            return victimPos + dir * standoff + new Vector3(0f, 0.55f + (index % 2) * 0.08f, 0f);
        }

        private static float PetalYaw(Vector3 from, Vector3 to)
        {
            float dx = to.x - from.x;
            float dz = to.z - from.z;
            if (dx * dx + dz * dz < 0.0004f) return 0f;
            // 贴图尖端在本地 (0,0,-1)，绕 Y 轴旋转后让尖端指向目标
            return Mathf.Atan2(-dx, -dz) * Mathf.Rad2Deg;
        }

        private Thing FindNextTarget(Vector3 center)
        {
            Map map = Map;
            if (map == null || owner == null || owner.Faction == null) return null;
            Thing best = null;
            float bestSq = SearchRadius * SearchRadius;
            IntVec3 centerCell = center.ToIntVec3();
            if (!centerCell.InBounds(map)) return null;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            if (pawns == null) return null;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p == owner || p.Dead || p.Destroyed || !p.Spawned) continue;
                if (p.Faction == null || !p.Faction.HostileTo(owner.Faction)) continue;
                float sq = (p.DrawPos - center).sqrMagnitude;
                if (sq > bestSq) continue;
                if (!GenSight.LineOfSight(centerCell, p.Position, map, true)) continue;
                bestSq = sq;
                best = p;
            }
            return best;
        }

        private void FireLaser(PetalState state, Thing victim)
        {
            float yaw = PetalYaw(state.pos, victim.DrawPos);
            Vector3 tipLocal = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -0.16f);
            state.beamFrom = state.pos + tipLocal;
            state.beamTo = victim.DrawPos + new Vector3(0f, 0.35f, 0f);
            state.beamAge = 0;
            state.hitPos = state.beamTo;
            state.hitAge = 0;

            DamageInfo info = new DamageInfo(
                DamageDefOf.Bullet,
                damage,
                armorPenetration,
                -1f,
                owner,
                null,
                null,
                DamageInfo.SourceCategory.ThingOrUnknown,
                victim);
            victim.TakeDamage(info);
        }

        public override void DynamicDrawPhaseAt(DrawPhase phase, Vector3 drawLoc, bool flip = false)
        {
            if (phase != DrawPhase.Draw || !launched) return;
            if (petalStates == null || petalStates.Count == 0) return;

            Graphic normalGraphic = def.graphic;
            Graphic pulseGraphic = GetPetalGraphic(1.06f);
            float now = GenTicks.TicksAbs;

            for (int i = 0; i < petalStates.Count; i++)
            {
                PetalState state = petalStates[i];
                if (state.phase == PhaseDone) continue;

                Vector3 bob = new Vector3(0f, Mathf.Sin(now * 0.09f + state.index * 1.9f) * 0.03f, 0f);
                Vector3 drawPos = state.pos + bob;
                float yaw;
                if (TargetValid(state.target))
                {
                    yaw = PetalYaw(state.pos, state.target.DrawPos);
                }
                else if (state.phase == PhaseFlying || state.phase == PhaseReturning)
                {
                    Vector3 dest = state.phase == PhaseFlying ? state.flightEnd : TV_GearSlotLayer.GetFunnelBoxPos(owner);
                    yaw = PetalYaw(state.pos, dest);
                }
                else
                {
                    yaw = 0f;
                }
                bool firing = state.beamAge < 3;
                if (firing)
                {
                    // 开火瞬间轻微后坐，枪口位置与光束保持一致
                    drawPos -= Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -0.03f);
                }
                Graphic graphic = firing && pulseGraphic != null ? pulseGraphic : normalGraphic;
                if (graphic != null) graphic.DrawFromDef(drawPos, Rot4.North, def, yaw);

                if (state.beamAge < BeamLifeTicks)
                {
                    float fade = 1f - (float)state.beamAge / BeamLifeTicks;
                    float width = 0.06f * fade;
                    DrawBeam(state.beamFrom, state.beamTo, width);
                }
                if (state.hitAge < HitLifeTicks)
                {
                    float fade = 1f - (float)state.hitAge / HitLifeTicks;
                    float size = 0.16f + 0.18f * fade;
                    DrawHitFlash(state.hitPos, size, fade);
                }
            }
        }

        private static Graphic GetPetalGraphic(float scale)
        {
            string key = scale.ToString("F2");
            Graphic graphic;
            if (PetalGraphicCache.TryGetValue(key, out graphic) && graphic != null) return graphic;
            ThingDef swarmDef = TVDefOf.TV_FunnelSwarm;
            if (swarmDef == null || swarmDef.graphic == null) return null;
            if (Mathf.Approximately(scale, 1f)) return swarmDef.graphic;
            graphic = swarmDef.graphic.GetCopy(swarmDef.graphic.drawSize * scale);
            PetalGraphicCache[key] = graphic;
            return graphic;
        }

        private static Material EnsureMaterial(ref Material mat, Color color)
        {
            if (mat == null)
            {
                mat = new Material(ShaderDatabase.Transparent);
                mat.color = color;
            }
            return mat;
        }

        private static void DrawBeam(Vector3 from, Vector3 to, float width)
        {
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length < 0.01f) return;
            Vector3 center = (from + to) * 0.5f;
            Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up);

            Material glow = EnsureMaterial(ref beamGlowMat, new Color(0.15f, 0.85f, 1f, 0.30f));
            Material mid = EnsureMaterial(ref beamMidMat, new Color(0.30f, 0.92f, 1f, 0.65f));
            Material core = EnsureMaterial(ref beamCoreMat, new Color(0.88f, 1f, 1f, 0.95f));

            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(center, rot, new Vector3(width * 2.4f, 1f, length)), glow, 0);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(center, rot, new Vector3(width * 1.3f, 1f, length)), mid, 0);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(center, rot, new Vector3(width * 0.45f, 1f, length)), core, 0);
        }

        private static void DrawHitFlash(Vector3 pos, float size, float fade)
        {
            Material mat = EnsureMaterial(ref hitMat, new Color(0.35f, 0.95f, 1f, 0.75f));
            Quaternion rot = Quaternion.Euler(0f, 40f * (GenTicks.TicksAbs % 360), 0f);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, rot, new Vector3(size, 1f, size)), mat, 0);
            Quaternion rot2 = Quaternion.Euler(0f, -40f * (GenTicks.TicksAbs % 360), 0f);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, rot2, new Vector3(size * 0.5f, 1f, size * 0.5f)), mat, 0);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref owner, "owner");
            Scribe_Values.Look(ref damage, "damage", 8f);
            Scribe_Values.Look(ref armorPenetration, "armorPenetration", 12f);
            Scribe_Values.Look(ref petalCount, "petalCount", 3);
            Scribe_Values.Look(ref shotsPerPetal, "shotsPerPetal", 3);
            Scribe_Values.Look(ref launched, "launched");
            Scribe_Collections.Look(ref petalStates, "petalStates", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (petalStates == null) petalStates = new List<PetalState>();
            }
        }
    }
}
