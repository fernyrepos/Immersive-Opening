using System;
using HarmonyLib;
using Verse;

namespace ImmersiveOpening
{
    public static class SurveillanceShiftCompat
    {
        private static readonly bool active;
        private static readonly Func<Map, IntVec3, bool> isVisible;
        private static readonly Func<bool> isLimited;

        static SurveillanceShiftCompat()
        {
            if (ModsConfig.IsActive("ferny.SurveillanceShift") is false) return;
            var stateType = AccessTools.TypeByName("SurveillanceShift.State");
            var visibleMethod = stateType == null ? null : AccessTools.Method(stateType, "IsVisible", new[] { typeof(Map), typeof(IntVec3) });
            var limitedGetter = stateType == null ? null : AccessTools.PropertyGetter(stateType, "IsLimitedAwareness");
            if (visibleMethod == null || limitedGetter == null) return;
            isVisible = (Func<Map, IntVec3, bool>)Delegate.CreateDelegate(typeof(Func<Map, IntVec3, bool>), visibleMethod);
            isLimited = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), limitedGetter);
            active = true;
        }

        public static bool Filtering => active && isLimited();

        public static bool IsVisible(Map map, IntVec3 cell)
        {
            return active is false || isLimited() is false || isVisible(map, cell);
        }

        public static void PickKeyframes(Map map, IntVec3 center, out IntVec3 start, out IntVec3 end)
        {
            start = RandomNear(map, center);
            end = RandomNear(map, center);
            if (Filtering is false) return;
            for (var attempt = 0; attempt < 200; attempt++)
            {
                var s = RandomNear(map, center);
                var e = RandomNear(map, center);
                var mid = new IntVec3((s.x + e.x) / 2, 0, (s.z + e.z) / 2);
                if (IsVisible(map, s) && IsVisible(map, e) && IsVisible(map, mid))
                {
                    start = s;
                    end = e;
                    return;
                }
            }
            var first = FindVisible(map, center);
            if (first.IsValid)
            {
                start = first;
                end = first;
            }
        }

        private static IntVec3 RandomNear(Map map, IntVec3 center)
        {
            var cell = center + new IntVec3(Rand.Range(-30, 30), 0, Rand.Range(-30, 30));
            cell.ClampInsideMap(map);
            return cell;
        }

        private static IntVec3 FindVisible(Map map, IntVec3 center)
        {
            var best = IntVec3.Invalid;
            var bestDist = int.MaxValue;
            foreach (var cell in map.AllCells)
            {
                if (isVisible(map, cell) is false) continue;
                var dist = cell.DistanceToSquared(center);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = cell;
                }
            }
            return best;
        }
    }
}
