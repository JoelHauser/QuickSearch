using System.Collections.Generic;
using EFT.Interactive;
using UnityEngine;

namespace QuickSearch.UI
{
    /// <summary>
    /// Where the loot card hangs: a point in the world beside the container. The card belongs
    /// to the container, not to the player's view: turning away takes it out of sight, turning
    /// back finds it where it was.
    ///
    /// "Right" and "left" are measured across the line from the player to the container, so
    /// they depend on where the player stands, never on where they look: turning the head does
    /// not move the card, walking around the container slides it gently around with them.
    ///
    /// Three spots are tried: right, left, above. A spot is used only if nothing solid (level
    /// geometry: the game's HighPolyWithTerrainMask, the mask its own looting code uses for
    /// walls) lies between the container and the spot, along the card's width, or between the
    /// player's eyes and the spot, so the card never seems to sit inside or behind a wall. The
    /// container's own model does not count as a wall. With no side clear, the card hangs on
    /// the container's front, facing the player: that spot is always in plain sight, since the
    /// player has just opened the container from there.
    ///
    /// The chosen side is kept while it stays clear, so the card does not hop; spots are
    /// re-tested five times a second, not every frame.
    /// </summary>
    internal sealed class CardAnchor
    {
        public enum Side
        {
            None,
            Right,
            Left,
            Above,
            Front
        }

        /// <summary>Gap between the container's bounds and the card's near edge.</summary>
        private const float Gap = 0.02f;

        /// <summary>About how far the card reaches out from its near edge at arm's length.</summary>
        private const float CardReach = 0.40f;

        private const float RecheckInterval = 0.2f;

        /// <summary>The card's middle sits at least this far above the container's base, so a box or body on the floor doesn't put the card in the floor.</summary>
        private const float MinLift = 0.5f;

        /// <summary>...but never higher than this far below the eyes, so a crouching player still sees it ahead.</summary>
        private const float BelowEye = 0.25f;

        private static readonly Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<RaycastHit> Hits = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<RaycastHit>(16); // IL2CPP array: the game fills it in place

        private readonly List<Collider> _colliders = new List<Collider>();
        private readonly List<Transform> _ignore = new List<Transform>();
        private readonly List<Transform> _containers = new List<Transform>();
        private Side _side = Side.None;
        private float _nextCheck;

        public CardAnchor(IEnumerable<LootableContainer> containers)
        {
            foreach (LootableContainer container in containers)
            {
                if (container == null)
                {
                    continue;
                }
                _containers.Add(container.transform);
                Collider collider = container.GetComponent<Collider>();
                if (collider != null)
                {
                    _colliders.Add(collider);
                }
                // The container's model (a cabinet's frame, a jacket's mesh) sits around its
                // interaction collider; rays may touch it on the way out.
                Transform model = container.transform.parent != null ? container.transform.parent : container.transform;
                if (!_ignore.Contains(model))
                {
                    _ignore.Add(model);
                }
            }
        }

        public Side CurrentSide => _side;

        /// <summary>The world point the card's near edge is pinned to, and on which side. False: use the fixed place.</summary>
        public bool TryGetAnchor(Camera camera, out Vector3 point, out Side side)
        {
            point = UMath.Vector3Zero;
            side = Side.None;
            if (camera == null || _colliders.Count == 0)
            {
                return false;
            }

            Bounds bounds = Bounds();
            Vector3 eye = camera.transform.position;
            Vector3 right = Across(eye, UMath.Center(bounds), camera);

            if (Time.unscaledTime >= _nextCheck)
            {
                _nextCheck = Time.unscaledTime + RecheckInterval;
                if (_side == Side.None || _side == Side.Front || !IsClear(_side, bounds, eye, right))
                {
                    _side = Side.Front;
                    foreach (Side candidate in Order)
                    {
                        if (IsClear(candidate, bounds, eye, right))
                        {
                            _side = candidate;
                            break;
                        }
                    }
                }
            }

            if (_side == Side.Front)
            {
                // On the face of the container nearest the player, pulled a hand's width towards
                // them: in plain sight, never in a wall.
                Vector3 face = bounds.ClosestPoint(eye);
                Vector3 toward = UMath.Sub(eye, face);
                point = Lift(UMath.Add(face, (UMath.SqrMagnitude(toward) > 0.0001f ? UMath.Mul(UMath.Normalized(toward), 0.08f) : UMath.Vector3Zero)), bounds, eye);
            }
            else
            {
                point = NearEdge(_side, bounds, right, eye);
            }
            side = _side;
            return true;
        }

        /// <summary>Distance from <paramref name="from"/> to the nearest point of any of the containers.</summary>
        public float DistanceFrom(Vector3 from)
        {
            float best = float.MaxValue;
            foreach (Collider collider in _colliders)
            {
                if (collider == null)
                {
                    continue;
                }
                Vector3 nearest = CanUseClosestPoint(collider) ? collider.ClosestPoint(from) : collider.bounds.ClosestPoint(from);
                best = UMath.Min(best, UMath.Distance(from, nearest));
            }
            if (best == float.MaxValue)
            {
                // No interaction collider to measure against: the containers' own positions.
                foreach (Transform container in _containers)
                {
                    if (container != null)
                    {
                        best = UMath.Min(best, UMath.Distance(from, container.position));
                    }
                }
            }
            return best;
        }

        private static readonly Side[] Order = { Side.Right, Side.Left, Side.Above };

        /// <summary>Centre of the container (of the whole group), for "is it in view".</summary>
        public Vector3 Centre()
        {
            if (_colliders.Count > 0 && _colliders[0] != null)
            {
                return UMath.Center(Bounds());
            }
            foreach (Transform container in _containers)
            {
                if (container != null)
                {
                    return container.position;
                }
            }
            return UMath.Vector3Zero;
        }

        private Bounds Bounds()
        {
            Bounds bounds = _colliders[0].bounds;
            for (int i = 1; i < _colliders.Count; i++)
            {
                if (_colliders[i] != null)
                {
                    bounds.Encapsulate(_colliders[i].bounds);
                }
            }
            return bounds;
        }

        /// <summary>Horizontal direction across the player's line to the container, to the player's right.</summary>
        private static Vector3 Across(Vector3 eye, Vector3 centre, Camera camera)
        {
            Vector3 toContainer = UMath.Sub(centre, eye);
            toContainer.y = 0f;
            if (UMath.SqrMagnitude(toContainer) < 0.0001f)
            {
                return Flatten(camera.transform.right);
            }
            return UMath.Normalized(UMath.Cross(UMath.Vector3Up, UMath.Normalized(toContainer)));
        }

        private static Vector3 Outward(Side side, Vector3 right)
        {
            switch (side)
            {
                case Side.Right: return Flatten(right);
                case Side.Left: return UMath.Neg(Flatten(right));
                default: return UMath.Vector3Up;
            }
        }

        private static Vector3 Flatten(Vector3 v)
        {
            v.y = 0f;
            return UMath.SqrMagnitude(v) > 0.0001f ? UMath.Normalized(v) : UMath.Vector3Right;
        }

        private readonly Vector3[] _edge = new Vector3[8];

        /// <summary>
        /// The card's near edge right beside the container as the player sees it. The container's own
        /// box is measured, not the box around it along the world's axes: that one is far wider than a
        /// container standing at an angle.
        /// </summary>
        private Vector3 BesideEdge(Vector3 outward, Bounds bounds, Vector3 eye)
        {
            Vector3 centre = UMath.Center(bounds);
            Vector3 spot = Lift(centre, bounds, eye);
            float dx = centre.x - eye.x, dy = centre.y - eye.y, dz = centre.z - eye.z;
            float length = (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
            bool sighted = length > AnchorMath.MinDepth;
            if (sighted)
            {
                dx /= length;
                dy /= length;
                dz /= length;
            }
            float reach = 0f;
            float slope = 0f;
            foreach (Collider collider in _colliders)
            {
                if (collider == null)
                {
                    continue;
                }
                Corners(collider);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = _edge[i];
                    float fromMiddle = (c.x - centre.x) * outward.x + (c.z - centre.z) * outward.z;
                    if (fromMiddle > reach)
                    {
                        reach = fromMiddle;
                    }
                    float depth = (c.x - eye.x) * dx + (c.y - eye.y) * dy + (c.z - eye.z) * dz;
                    if (depth < AnchorMath.MinDepth)
                    {
                        sighted = false;
                        continue;
                    }
                    float side = ((c.x - eye.x) * outward.x + (c.z - eye.z) * outward.z) / depth;
                    if (side > slope)
                    {
                        slope = side;
                    }
                }
            }
            float spotDepth = (spot.x - eye.x) * dx + (spot.y - eye.y) * dy + (spot.z - eye.z) * dz;
            float offset = AnchorMath.EdgeOffset(sighted ? slope : 0f, spotDepth, reach, Gap,
                _containers.Count == 1 ? AnchorMath.SingleCap : float.MaxValue, length);
            spot.x += outward.x * offset;
            spot.z += outward.z * offset;
            return spot;
        }

        /// <summary>The collider's eight corners into <see cref="_edge"/>: turned with it for a box, else its bounds.</summary>
        private void Corners(Collider collider)
        {
            BoxCollider box = collider.TryCast<BoxCollider>();
            Transform turned = box != null ? box.transform : null;
            Vector3 centre, half;
            if (box != null)
            {
                centre = box.center;
                half = box.size;
                half.x *= 0.5f;
                half.y *= 0.5f;
                half.z *= 0.5f;
            }
            else
            {
                Bounds around = collider.bounds;
                centre = UMath.Center(around);
                half = UMath.Extents(around);
            }
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = centre;
                corner.x += (i & 1) == 0 ? half.x : -half.x;
                corner.y += (i & 2) == 0 ? half.y : -half.y;
                corner.z += (i & 4) == 0 ? half.z : -half.z;
                _edge[i] = turned != null ? turned.TransformPoint(corner) : corner;
            }
        }

        private Vector3 NearEdge(Side side, Bounds bounds, Vector3 right, Vector3 eye)
        {
            Vector3 outward = Outward(side, right);
            if (side != Side.Above)
            {
                return BesideEdge(outward, bounds, eye);
            }
            Vector3 e = UMath.Extents(bounds);
            float reach = UMath.Abs(e.x * outward.x) + UMath.Abs(e.y * outward.y) + UMath.Abs(e.z * outward.z);
            Vector3 point = UMath.Add(UMath.Center(bounds), UMath.Mul(outward, (reach + Gap)));
            return point;
        }

        /// <summary>Raises a spot beside a low container (a weapon box or a body on the floor) to a height the card can hang at.</summary>
        private static Vector3 Lift(Vector3 point, Bounds bounds, Vector3 eye)
        {
            float lowest = UMath.Min(UMath.Min(bounds).y + MinLift, eye.y - BelowEye);
            if (point.y < lowest)
            {
                point.y = lowest;
            }
            return point;
        }

        private bool IsClear(Side side, Bounds bounds, Vector3 eye, Vector3 right)
        {
            Vector3 near = NearEdge(side, bounds, right, eye);
            Vector3 far = UMath.Add(near, UMath.Mul(Outward(side, right), CardReach));
            return Unblocked(UMath.Center(bounds), near) && Unblocked(near, far) && Unblocked(eye, near) && Unblocked(eye, far);
        }

        private bool Unblocked(Vector3 from, Vector3 to)
        {
            Vector3 direction = UMath.Sub(to, from);
            float distance = UMath.Magnitude(direction);
            if (distance < 0.001f)
            {
                return true;
            }
            int count = Physics.RaycastNonAlloc(from, UMath.Div(direction, distance), Hits, distance,
                LayersMaskController.HighPolyWithTerrainMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!IsOwn(Hits[i].transform))
                {
                    return false;
                }
            }
            return true;
        }

        private bool IsOwn(Transform hit)
        {
            if (hit == null)
            {
                return true;
            }
            foreach (Transform model in _ignore)
            {
                if (model != null && hit.IsChildOf(model))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>SPT 5: MeshCollider.convex can't be asked (the client lacks that engine call, it throws), so mesh colliders are measured by their bounds.</summary>
        private static bool CanUseClosestPoint(Collider collider)
        {
            return collider?.TryCast<BoxCollider>() != null || collider?.TryCast<SphereCollider>() != null || collider?.TryCast<CapsuleCollider>() != null;
        }
    }
}
