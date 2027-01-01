using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Steers along the published trail network toward a selected destination.</summary>
    public static class RainbowTrailNavigator
    {
        private const int Samples = 32;
        private const int MaxNodes = 32;
        private static Vector2[,] points;
        private static float[,] lengths, distances;
        private static int[,] ends;
        private static Vector2[] nodes;
        private static int nodeCount;

        private static int Node(Vector2 p)
        {
            for (int i = 0; i < nodeCount; i++)
                if ((nodes[i] - p).sqrMagnitude < .01f) return i;
            if (nodeCount == MaxNodes) return -1;
            nodes[nodeCount] = p;
            return nodeCount++;
        }

        private static bool Initialize()
        {
            if (distances != null) return true;
            int count = RainbowExpanseWayfinding.TrailCount;
            if (count <= 0) return false;
            points = new Vector2[count, Samples + 1];
            lengths = new float[count, Samples + 1];
            ends = new int[count, 2];
            nodes = new Vector2[MaxNodes];
            nodeCount = 0;
            for (int e = 0; e < count; e++)
            {
                for (int s = 0; s <= Samples; s++)
                {
                    points[e,s] = RainbowExpanseWayfinding.TrailPoint(e, s / (float)Samples);
                    if (s > 0) lengths[e,s] = lengths[e,s-1] + Vector2.Distance(points[e,s-1], points[e,s]);
                }
                ends[e,0] = Node(points[e,0]);
                ends[e,1] = Node(points[e,Samples]);
                if (ends[e,0] < 0 || ends[e,1] < 0) return false;
            }
            distances = new float[nodeCount, nodeCount];
            for (int a = 0; a < nodeCount; a++)
            for (int b = 0; b < nodeCount; b++)
                distances[a,b] = a == b ? 0f : float.PositiveInfinity;
            for (int e = 0; e < count; e++)
            {
                int a = ends[e,0], b = ends[e,1];
                distances[a,b] = distances[b,a] = Mathf.Min(distances[a,b], lengths[e,Samples]);
            }
            for (int k = 0; k < nodeCount; k++)
            for (int a = 0; a < nodeCount; a++)
            for (int b = 0; b < nodeCount; b++)
                distances[a,b] = Mathf.Min(distances[a,b], distances[a,k] + distances[k,b]);
            return true;
        }

        private static void Nearest(Vector2 p, out int edge, out float along, out Vector2 projected)
        {
            edge = 0; along = 0f; projected = points[0,0];
            float best = float.PositiveInfinity;
            for (int e = 0; e < ends.GetLength(0); e++)
            for (int s = 0; s < Samples; s++)
            {
                Vector2 a = points[e,s], v = points[e,s+1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p-a, v) / Mathf.Max(v.sqrMagnitude, .0001f));
                Vector2 q = a + t*v;
                float d = (q-p).sqrMagnitude;
                if (d >= best) continue;
                best = d; edge = e; projected = q;
                along = Mathf.Lerp(lengths[e,s], lengths[e,s+1], t);
            }
        }

        private static Vector2 AtDistance(int e, float d)
        {
            d = Mathf.Clamp(d, 0f, lengths[e,Samples]);
            for (int s = 1; s <= Samples; s++)
                if (lengths[e,s] >= d)
                    return Vector2.Lerp(points[e,s-1], points[e,s],
                        Mathf.InverseLerp(lengths[e,s-1], lengths[e,s], d));
            return points[e,Samples];
        }

        /// <summary>Returns true when a trail lookahead should replace the direct target.</summary>
        public static bool TryGetLookahead(Vector3 player, Vector3 target, out Vector3 lookahead)
        {
            if (TryGetSignalReturn(player, target, out lookahead)) return true;
            Vector2 delta = new Vector2(target.x - player.x, target.z - player.z);
            if (delta.sqrMagnitude <= 35f * 35f && (player.x <= -50f) == (target.x <= -50f))
            {
                lookahead = target;
                return false;
            }
            return TryGetSteeringPoint(player, target, out lookahead);
        }

        // Project onto a sampled spur so a waypoint follows the same ground
        // marks that players can see. Return to its junction when leaving it.
        private static void ProjectSpur(Vector2 p, System.Func<float, Vector2> route,
            out float progress, out float distance, out float length)
        {
            progress = 0f;
            distance = float.PositiveInfinity;
            length = 0f;
            for (int i = 0; i < Samples; i++)
            {
                Vector2 a = route(i / (float)Samples);
                Vector2 v = route((i + 1) / (float)Samples) - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, v) / Mathf.Max(v.sqrMagnitude, .0001f));
                float d = (p - (a + t * v)).sqrMagnitude;
                if (d < distance)
                {
                    distance = d;
                    progress = (i + t) / Samples;
                }
                length += v.magnitude;
            }
        }

        private static Vector3 GroundPoint(Vector2 p)
            => new Vector3(p.x, RainbowExpanseTerrain.HeightAt(p.x, p.y), p.y);

        // Shared by the painted trail and the objective lookahead.
        public static Vector2 SignalReturnPoint(float t)
        {
            t = Mathf.Clamp01(t) * 4f;
            if (t < 1f) return Vector2.Lerp(new Vector2(8.8f, 18.4f), new Vector2(9.4f, 21.5f), t);
            if (t < 2f) return Vector2.Lerp(new Vector2(9.4f, 21.5f), new Vector2(10f, 25.5f), t - 1f);
            if (t < 3f) return Vector2.Lerp(new Vector2(10f, 25.5f), new Vector2(5f, 27f), t - 2f);
            return Vector2.Lerp(new Vector2(5f, 27f), new Vector2(0f, 27.5f), t - 3f);
        }

        private static bool TryGetSignalReturn(Vector3 from, Vector3 goal, out Vector3 point)
        {
            point = goal;
            if (goal.z < 27f || from.z < 16f || from.z > 29f || from.x < -3f || from.x > 13f) return false;
            ProjectSpur(new Vector2(from.x, from.z), SignalReturnPoint,
                out float progress, out float distance, out float length);
            if (distance > 3f * 3f || progress >= .98f) return false;
            point = GroundPoint(SignalReturnPoint(Mathf.Min(1f, progress + 2.5f / Mathf.Max(1f, length))));
            return true;
        }

        /// <summary>Returns a ground-level lookahead, or the destination within 35 metres.</summary>
        public static bool TryGetSteeringPoint(Vector3 from, Vector3 goal, out Vector3 point)
        {
            if (TryGetSignalReturn(from, goal, out point)) return true;
            point = goal;
            Vector2 p = new Vector2(from.x, from.z), g = new Vector2(goal.x, goal.z);
            // Open outer land allows a direct final approach to nearby deposits.
            // Check this before spur-return logic so a player beside a junction
            // can leave the trail toward a landmark beyond that spur.
            if (p.x < -65f && g.x < -65f && (p-g).sqrMagnitude <= 200f*200f
                && (g-RainbowSummitTrail.TrailPoint(1f)).sqrMagnitude >= 55f*55f
                && (g-RainbowPulleyTrail.TrailPoint(1f)).sqrMagnitude >= 35f*35f
                && (g-RainbowCreekTrail.TrailPoint(1f)).sqrMagnitude >= 35f*35f)
                return true;
            // Starloom branches north from the last regional hub. Follow its
            // marked land approach before joining the regional trail graph.
            Vector2 summitStart = RainbowSummitTrail.TrailPoint(0f);
            Vector2 summitEnd = RainbowSummitTrail.TrailPoint(1f);
            ProjectSpur(p, RainbowSummitTrail.TrailPoint, out float summitProgress,
                out float summitDistance, out float summitLength);
            bool towardSummit = (g - summitEnd).sqrMagnitude < 55f * 55f;
            if (towardSummit)
            {
                // Once on the summit, each vane can be approached freely.
                if ((p - summitEnd).sqrMagnitude < 55f * 55f) return true;
                if (summitDistance < 12f * 12f && summitProgress > .04f)
                {
                    point = GroundPoint(RainbowSummitTrail.TrailPoint(
                        Mathf.Min(1f, summitProgress + 15f / Mathf.Max(1f, summitLength))));
                    return true;
                }
                g = summitStart;
                goal = GroundPoint(g);
                point = goal;
            }
            else if (summitDistance < 12f * 12f && summitProgress > .06f
                && (p - summitStart).sqrMagnitude > 12f * 12f)
            {
                point = GroundPoint(RainbowSummitTrail.TrailPoint(
                    Mathf.Max(0f, summitProgress - 15f / Mathf.Max(1f, summitLength))));
                return true;
            }
            // Pulley Yard has a marked spur from Paperwind. Follow it in
            // either direction, joining the regional network at its mouth.
            Vector2 pulleyStart = RainbowPulleyTrail.TrailPoint(0f);
            Vector2 pulleyEnd = RainbowPulleyTrail.TrailPoint(1f);
            bool towardPulley = (g - pulleyEnd).sqrMagnitude < 35f * 35f;
            ProjectSpur(p, RainbowPulleyTrail.TrailPoint, out float pulleyProgress,
                out float pulleyDistance, out float pulleyLength);
            if (towardPulley)
            {
                if ((p - g).sqrMagnitude < 18f * 18f) return true;
                if (pulleyDistance < 12f * 12f
                    && (pulleyProgress > .04f || (p - pulleyStart).sqrMagnitude < 10f * 10f))
                {
                    point = GroundPoint(RainbowPulleyTrail.TrailPoint(
                        Mathf.Min(1f, pulleyProgress + 15f / Mathf.Max(1f, pulleyLength))));
                    return true;
                }
                g = pulleyStart;
                goal = GroundPoint(g);
                point = goal;
            }
            else if (pulleyDistance < 12f * 12f && pulleyProgress > .06f
                && (p - pulleyStart).sqrMagnitude > 12f * 12f)
            {
                point = GroundPoint(RainbowPulleyTrail.TrailPoint(
                    Mathf.Max(0f, pulleyProgress - 15f / Mathf.Max(1f, pulleyLength))));
                return true;
            }
            // Creekside branches from the interior of a regional trail. Approach
            // the junction on the regional graph, then follow the spur itself.
            Vector2 creekEnd = RainbowCreekTrail.TrailPoint(1f);
            Vector2 creekJunction = RainbowCreekTrail.TrailPoint(0f);
            ProjectSpur(p, RainbowCreekTrail.TrailPoint, out float creekProgress,
                out float creekDistance, out float creekLength);
            bool towardCreek = (g - creekEnd).sqrMagnitude < 35f * 35f;
            if (towardCreek)
            {
                Vector2 junction = RainbowCreekTrail.TrailPoint(0f);
                float bestDistance = float.PositiveInfinity;
                float progress = 0f;
                for (int i = 0; i < Samples; i++)
                {
                    Vector2 a = RainbowCreekTrail.TrailPoint(i / (float)Samples);
                    Vector2 v = RainbowCreekTrail.TrailPoint((i + 1) / (float)Samples) - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, v) / Mathf.Max(v.sqrMagnitude, .0001f));
                    float distance = (p - (a + t * v)).sqrMagnitude;
                    if (distance >= bestDistance) continue;
                    bestDistance = distance;
                    progress = (i + t) / Samples;
                }
                if (bestDistance < 12f * 12f && (progress > .04f || (p-junction).sqrMagnitude < 10f * 10f))
                {
                    if ((p-g).sqrMagnitude < 18f * 18f) return true;
                    float length = Mathf.Max(Vector2.Distance(junction, creekEnd), 1f);
                    Vector2 creekNext = RainbowCreekTrail.TrailPoint(Mathf.Min(1f, progress + 15f / length));
                    point = new Vector3(creekNext.x, RainbowExpanseTerrain.HeightAt(creekNext.x, creekNext.y), creekNext.y);
                    return true;
                }
                g = junction;
                goal = new Vector3(g.x, RainbowExpanseTerrain.HeightAt(g.x, g.y), g.y);
                point = goal;
            }
            else if (creekDistance < 12f * 12f && creekProgress > .06f
                && (p - creekJunction).sqrMagnitude > 12f * 12f)
            {
                // Returning from the lookout follows the marked bank to its
                // junction before joining the regional network. A nearby goal
                // on the same spur can still be approached directly.
                ProjectSpur(g, RainbowCreekTrail.TrailPoint, out float goalProgress,
                    out float goalDistance, out _);
                float step = 15f / Mathf.Max(1f, creekLength);
                if (goalDistance < 12f * 12f && goalProgress > .06f)
                {
                    float nextProgress = Mathf.MoveTowards(creekProgress, goalProgress, step);
                    point = GroundPoint(RainbowCreekTrail.TrailPoint(nextProgress));
                    return true;
                }
                point = GroundPoint(RainbowCreekTrail.TrailPoint(Mathf.Max(0f, creekProgress - step)));
                return true;
            }
            // The hub and outer land meet only on the narrow west connector.
            // Approach its mouth before crossing, even for nearby destinations.
            bool fromLand = p.x <= -50f, goalLand = g.x <= -50f;
            if (fromLand != goalLand)
            {
                Vector2 mouth = new Vector2(-16f, 31f);
                Vector2 hub = new Vector2(-10f, 31f);
                Vector2 land = new Vector2(-55f, 31f);
                Vector2 crossing;
                if (goalLand)
                    crossing = p.x > -13f || Mathf.Abs(p.y - 31f) > 2.5f ? mouth : land;
                else
                    crossing = p.x < -58f || Mathf.Abs(p.y - 31f) > 2.5f ? land : hub;
                var origin = new Vector3(crossing.x, Mathf.Max(from.y, goal.y) + 40f, crossing.y);
                float y = from.y;
                if (Physics.Raycast(origin, Vector3.down, out var hit, 100f,
                        SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                    y = hit.point.y;
                point = new Vector3(crossing.x, y, crossing.y);
                return true;
            }
            if ((g-p).sqrMagnitude <= 35f*35f) return true;
            if (!Initialize()) return false;
            Nearest(p, out int e, out float d, out Vector2 projected);
            Nearest(g, out int target, out float gd, out Vector2 targetProjection);
            // A deposit or landmark can sit well off the painted network.
            // Leave the trail once its closest approach is within reach;
            // otherwise the marker circles the projection indefinitely.
            float offTrail = Vector2.Distance(g, targetProjection);
            if (p.x < -65f && g.x < -65f && offTrail > 15f && offTrail < 250f
                && Vector2.Distance(p, g) <= offTrail + 20f)
                return true;
            float total = lengths[e,Samples], targetTotal = lengths[target,Samples];
            float best = e == target ? Mathf.Abs(gd-d) : float.PositiveInfinity;
            bool sameEdgeDirect = e == target;
            int direction = gd >= d ? 1 : -1;
            for (int a = 0; a < 2; a++)
            for (int b = 0; b < 2; b++)
            {
                float candidate = (a == 0 ? d : total-d)
                    + distances[ends[e,a],ends[target,b]] + (b == 0 ? gd : targetTotal-gd);
                if (candidate >= best) continue;
                best = candidate; direction = a == 0 ? -1 : 1; sameEdgeDirect = false;
            }
            if (float.IsInfinity(best)) return false;
            Vector2 next;
            if ((projected-p).sqrMagnitude > 15f*15f) next = projected;
            else
            {
                float toEnd = direction > 0 ? total-d : d;
                if (sameEdgeDirect)
                    next = AtDistance(e, d + direction * Mathf.Min(15f, Mathf.Abs(gd-d)));
                else if (toEnd >= 15f)
                    next = AtDistance(e, d + direction * 15f);
                else
                {
                    // Carry the unused lookahead across the junction. Returning the
                    // junction itself can strand a player who stops short of it.
                    next = AtDistance(e, direction > 0 ? total : 0f);
                    int node = ends[e, direction > 0 ? 1 : 0];
                    float shortest = float.PositiveInfinity;
                    for (int link = 0; link < ends.GetLength(0); link++)
                    for (int side = 0; side < 2; side++)
                    {
                        if (ends[link,side] != node || link == e) continue;
                        float cost = lengths[link,Samples] + Mathf.Min(
                            distances[ends[link,1-side],ends[target,0]] + gd,
                            distances[ends[link,1-side],ends[target,1]] + targetTotal-gd);
                        if (link == target) cost = side == 0 ? gd : targetTotal-gd;
                        if (cost >= shortest) continue;
                        shortest = cost;
                        float step = Mathf.Min(15f-toEnd, link == target
                            ? (side == 0 ? gd : targetTotal-gd) : lengths[link,Samples]);
                        next = AtDistance(link, side == 0 ? step : lengths[link,Samples]-step);
                    }
                }
            }
            point = new Vector3(next.x, RainbowExpanseTerrain.HeightAt(next.x, next.y), next.y);
            return true;
        }
    }
}

