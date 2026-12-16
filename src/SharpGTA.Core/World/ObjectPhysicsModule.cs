using System;
using System.Collections.Generic;
using System.Globalization;
using SharpGTA.Mathematics;
using SharpGTA.Runtime;

namespace SharpGTA.World
{
    /// <summary>
    /// Vertical motion for gameplay objects: the `CPhysical::ApplyGravity` half of a body.
    /// Every tick a tracked object loses `GRAVITY * timeStep` of vertical speed, moves by
    /// `speed * timeStep` and lands on the static COLL surface under it. This is still not
    /// `CPhysical`: there is no horizontal collision, no friction, no rotation, no bounce and
    /// no interaction with other entities. The horizontal speed a body already has from
    /// `DynamicEntityModule` is left untouched, which is why the module only owns the vertical
    /// axis and zeroes `Velocity.Z` on adoption.
    /// </summary>
    public sealed class ObjectPhysicsModule : ISimulationModule, IStateSerializable
    {
        /// <summary>`GRAVITY` from Physical.h, in units per 50 Hz step squared, as in the walker.</summary>
        private const float Gravity = 0.008f;

        /// <summary>How far below the feet the ground probe looks, the character walker's window.</summary>
        private const float GroundProbeBelow = 60.0f;

        /// <summary>
        /// Look-up window above the feet. It is deliberately tiny, unlike the walker's step
        /// height: an object must not pop up onto a kerb or a road deck above it, only settle on
        /// the surface it actually falls onto.
        /// </summary>
        private const float GroundProbeAbove = 0.05f;

        /// <summary>Gap at which a slow body settles instead of hovering a hair above the surface.</summary>
        private const float SnapDistance = 0.02f;

        /// <summary>Vertical speed below which a body touching the ground counts as landed.</summary>
        private const float RestSpeed = 0.1f;

        /// <summary>Safety floor for a body falling out of the world (there is no water plane yet).</summary>
        private const float MinimumZ = -100.0f;

        /// <summary>
        /// Spawn-time look-up window. A scripted spawn carries a raw Z, not a ground height, so
        /// an object can start inside the terrain (the headless `--spawn-objects` plane is a
        /// flat Z, three units below the III cliff at the same X/Y). Creation pushes a body out
        /// of the world like `CPhysical` does, so adoption puts it on the surface above it once;
        /// the per-tick step below never lifts a body, it only lands or falls.
        /// </summary>
        private const float SpawnSnapAbove = 12.0f;

        private readonly StaticWorld world;
        private readonly Dictionary<DynamicEntity, Body> bodies = new Dictionary<DynamicEntity, Body>();
        private readonly List<DynamicEntity> trackedEntities = new List<DynamicEntity>();
        private readonly List<DynamicEntity> staleBuffer = new List<DynamicEntity>();
        private int landings;
        private int spawnSnapped;
        private float maximumFall;
        private float maximumFallSpeed;
        private float maximumPenetration;

        public ObjectPhysicsModule(StaticWorld world)
        {
            if (world == null)
                throw new ArgumentNullException("world");
            this.world = world;
        }

        public string Name { get { return "ObjectPhysics"; } }

        /// <summary>
        /// Adds gravity to an entity whose kind is not <see cref="WorldEntityKind.Object"/>.
        /// Objects are picked up automatically from <see cref="StaticWorld.DynamicEntities"/>.
        /// </summary>
        public void Track(DynamicEntity entity)
        {
            if (entity == null)
                throw new ArgumentNullException("entity");
            if (!trackedEntities.Contains(entity))
                trackedEntities.Add(entity);
        }

        /// <summary>Vertical speed of one tracked body in GTA 50 Hz units, 0 when untracked.</summary>
        public float GetVerticalSpeed(DynamicEntity entity)
        {
            Body body = Find(entity);
            return body == null ? 0.0f : body.VerticalSpeed;
        }

        /// <summary>True while a tracked body has ground under its feet at the last step.</summary>
        public bool IsGrounded(DynamicEntity entity)
        {
            Body body = Find(entity);
            return body != null && body.Grounded;
        }

        /// <summary>True when the body is grounded and its vertical speed is exactly zero.</summary>
        public bool IsAtRest(DynamicEntity entity)
        {
            Body body = Find(entity);
            return body != null && body.AtRest;
        }

        /// <summary>
        /// True when the last ground query found no surface within the probe window, which is
        /// the "falling over the void" case rather than a normal fall onto a road. A body the
        /// module does not track reports true: it has no evidence of a void.
        /// </summary>
        public bool HasGround(DynamicEntity entity)
        {
            Body body = Find(entity);
            return body == null || body.HasGround;
        }

        public ObjectPhysicsReport GetReport()
        {
            ObjectPhysicsReport report = new ObjectPhysicsReport();
            report.Objects = bodies.Count;
            foreach (KeyValuePair<DynamicEntity, Body> pair in bodies)
            {
                Body body = pair.Value;
                if (body.Grounded)
                    report.Grounded++;
                else
                    report.Airborne++;
                if (body.AtRest)
                    report.AtRest++;
                if (!body.HasGround)
                    report.NoGround++;
            }
            report.Landings = landings;
            report.Snapped = spawnSnapped;
            report.AirborneTicks = 0;
            foreach (KeyValuePair<DynamicEntity, Body> pair in bodies)
                report.AirborneTicks += pair.Value.AirborneTicks;
            report.MaximumFall = maximumFall;
            report.MaximumFallSpeed = maximumFallSpeed;
            report.MaximumPenetration = maximumPenetration;
            return report;
        }

        public void Process(SimulationContext context)
        {
            if (context == null)
                throw new ArgumentNullException("context");
            float timeStep = context.Time.TimeStep;
            if (!(timeStep > 0.0f))
                return;
            PruneDespawned();
            // Iterating the world's spawn order, not the dictionary, keeps state and diagnostics
            // independent of hash-table ordering.
            IList<WorldEntity> entities = world.DynamicEntities;
            for (int i = 0; i < entities.Count; i++)
            {
                DynamicEntity entity = entities[i] as DynamicEntity;
                if (entity == null || !IsTracked(entity))
                    continue;
                Body body = Find(entity);
                if (body == null)
                {
                    body = Adopt(entity);
                    bodies.Add(entity, body);
                }
                Step(body, timeStep);
            }
        }

        private bool IsTracked(DynamicEntity entity)
        {
            if (entity.Kind == WorldEntityKind.Object)
                return true;
            for (int i = 0; i < trackedEntities.Count; i++)
            {
                if (ReferenceEquals(trackedEntities[i], entity))
                    return true;
            }
            return false;
        }

        private Body Find(DynamicEntity entity)
        {
            if (entity == null)
                return null;
            Body body;
            return bodies.TryGetValue(entity, out body) ? body : null;
        }

        /// <summary>
        /// Starts tracking a body. Its current vertical speed becomes the initial fall speed and
        /// the vertical axis is taken away from the linear integrator, which would otherwise add
        /// the same speed a second time; horizontal velocity is preserved bit for bit.
        /// </summary>
        private Body Adopt(DynamicEntity entity)
        {
            Body body = new Body();
            body.Entity = entity;
            body.VerticalSpeed = entity.Velocity.Z;
            body.FallStartZ = entity.Position.Z;
            Vector3 velocity = entity.Velocity;
            entity.Velocity = new Vector3(velocity.X, velocity.Y, 0.0f);
            // Spawn placement: put a body that starts inside the terrain on the surface above it
            // (see SpawnSnapAbove). Only the first tick of ownership does this; a body that is
            // already in the air over lower ground keeps its Z and simply falls.
            Vector3 position = entity.Position;
            StaticWorldHit above;
            if (world.QueryVertical(position.X, position.Y, position.Z + SpawnSnapAbove,
                position.Z, out above) && above.Position.Z > position.Z)
            {
                world.MoveEntity(entity, new Vector3(position.X, position.Y, above.Position.Z));
                body.FallStartZ = above.Position.Z;
                spawnSnapped++;
            }
            return body;
        }

        private void PruneDespawned()
        {
            if (bodies.Count == 0)
                return;
            staleBuffer.Clear();
            // Only keys are read here; the query order cannot influence simulation state.
            foreach (KeyValuePair<DynamicEntity, Body> pair in bodies)
            {
                if (!IsSpawned(pair.Key))
                    staleBuffer.Add(pair.Key);
            }
            for (int i = 0; i < staleBuffer.Count; i++)
                bodies.Remove(staleBuffer[i]);
            staleBuffer.Clear();
        }

        private bool IsSpawned(DynamicEntity entity)
        {
            WorldEntity current;
            if (!world.TryGetEntity(entity.Kind, entity.Handle, out current))
                return false;
            return ReferenceEquals(current, entity);
        }

        /// <summary>
        /// One gravity step plus ground contact. The body keeps its X/Y exactly where the linear
        /// integrator left it; only Z is resolved here.
        /// </summary>
        private void Step(Body body, float timeStep)
        {
            DynamicEntity entity = body.Entity;
            bool wasAirborne = body.Airborne;
            Vector3 position = entity.Position;

            StaticWorldHit ground;
            bool hasGround = world.QueryVertical(position.X, position.Y,
                position.Z + GroundProbeAbove, position.Z - GroundProbeBelow, out ground);
            body.HasGround = hasGround;

            body.VerticalSpeed -= Gravity * timeStep;
            float fallSpeed = body.VerticalSpeed < 0.0f ? -body.VerticalSpeed : body.VerticalSpeed;
            if (fallSpeed > maximumFallSpeed)
                maximumFallSpeed = fallSpeed;

            float nextZ = position.Z + body.VerticalSpeed * timeStep;
            bool grounded = false;
            if (hasGround)
            {
                float gap = nextZ - ground.Position.Z;
                // Land when the feet reach the surface in this step, or when the body is already
                // a hair above it and falling too slowly to close the gap. That second rule is
                // the landing damper: without it a resting body flickers between airborne and
                // grounded forever and every tick hashes as a different state.
                bool lands = gap <= 0.0f ||
                    (gap <= SnapDistance && body.VerticalSpeed <= 0.0f && fallSpeed <= RestSpeed);
                if (lands)
                {
                    nextZ = ground.Position.Z;
                    body.VerticalSpeed = 0.0f;
                    grounded = true;
                }
            }
            if (nextZ < MinimumZ)
            {
                // Nothing to land on: the body stops at a floor and stays flagged HasGround=false
                // so the summary can show that the void, not a road, ended the fall.
                nextZ = MinimumZ;
                body.VerticalSpeed = 0.0f;
                grounded = false;
            }

            if (!grounded)
            {
                if (!body.Airborne)
                {
                    body.Airborne = true;
                    body.FallStartZ = position.Z;
                }
                body.Grounded = false;
                float fallen = body.FallStartZ - nextZ;
                if (fallen > maximumFall)
                    maximumFall = fallen;
            }
            else
            {
                if (body.Airborne)
                {
                    // The landing tick is the last tick of the fall, so its distance has to be
                    // counted here; the airborne branch above never sees it.
                    float landed = body.FallStartZ - nextZ;
                    if (landed > maximumFall)
                        maximumFall = landed;
                    body.Airborne = false;
                    landings++;
                }
                body.Grounded = true;
            }
            if (wasAirborne || body.Airborne)
                body.AirborneTicks++;
            // Residual overlap with the surface after resolution; the landing clamp should keep
            // it at zero, so a positive value means the body really sank into the world.
            if (hasGround)
            {
                float penetration = ground.Position.Z - nextZ;
                if (penetration > maximumPenetration)
                    maximumPenetration = penetration;
            }

            if (Math.Abs(nextZ - position.Z) > 0.0001f)
                world.MoveEntity(entity, new Vector3(position.X, position.Y, nextZ));
        }

        /// <summary>
        /// Position and horizontal velocity are already hashed by `DynamicEntityModule`; the
        /// vertical speed and contact flags live here, so they have to be hashed too or a
        /// regression in the fall would not change the state.
        /// </summary>
        public void WriteState(StateWriter writer)
        {
            if (writer == null)
                throw new ArgumentNullException("writer");
            IList<WorldEntity> entities = world.DynamicEntities;
            int count = 0;
            for (int i = 0; i < entities.Count; i++)
            {
                DynamicEntity entity = entities[i] as DynamicEntity;
                if (entity != null && bodies.ContainsKey(entity))
                    count++;
            }
            writer.WriteInt32(count);
            for (int i = 0; i < entities.Count; i++)
            {
                DynamicEntity entity = entities[i] as DynamicEntity;
                if (entity == null)
                    continue;
                Body body;
                if (!bodies.TryGetValue(entity, out body))
                    continue;
                writer.WriteInt32(entity.Handle);
                writer.WriteSingle(body.VerticalSpeed);
                writer.WriteSingle(body.FallStartZ);
                writer.WriteByte(body.Grounded ? (byte)1 : (byte)0);
                writer.WriteByte(body.AtRest ? (byte)1 : (byte)0);
                writer.WriteByte(body.HasGround ? (byte)1 : (byte)0);
                writer.WriteInt32(body.AirborneTicks);
            }
        }

        /// <summary>Per-body vertical state; positions and horizontal velocity stay on the entity.</summary>
        private sealed class Body
        {
            internal DynamicEntity Entity;
            internal float VerticalSpeed;
            internal float FallStartZ;
            internal bool Grounded;
            internal bool Airborne;
            internal bool HasGround;
            internal int AirborneTicks;

            internal bool AtRest { get { return Grounded && VerticalSpeed == 0.0f; } }
        }
    }

    /// <summary>
    /// Snapshot of vertical object physics: contact state for diagnostics plus the extremes the
    /// run reached, so a fall that never lands (the void case) is still visible in numbers.
    /// </summary>
    public sealed class ObjectPhysicsReport
    {
        /// <summary>Bodies tracked at the moment of the snapshot.</summary>
        public int Objects { get; internal set; }

        public int Grounded { get; internal set; }

        /// <summary>Tracked bodies whose last step did not touch the ground.</summary>
        public int Airborne { get; internal set; }

        public int AtRest { get; internal set; }

        /// <summary>Bodies with no COLL surface inside the probe window (falling over the void).</summary>
        public int NoGround { get; internal set; }

        /// <summary>Completed falls, one per airborne-to-grounded transition.</summary>
        public int Landings { get; internal set; }

        /// <summary>Bodies created inside the terrain and placed on the surface above them.</summary>
        public int Snapped { get; internal set; }

        /// <summary>Summed ticks spent airborne, the "how long do they fall" number.</summary>
        public int AirborneTicks { get; internal set; }

        /// <summary>Deepest fall seen, in world units, landed or still falling.</summary>
        public float MaximumFall { get; internal set; }

        /// <summary>Fastest vertical speed reached, in units per 50 Hz step.</summary>
        public float MaximumFallSpeed { get; internal set; }

        /// <summary>Deepest residual overlap with the ground, in units; zero is the healthy value.</summary>
        public float MaximumPenetration { get; internal set; }

        public string Format()
        {
            return "World-Physics: objects=" + Objects.ToString(CultureInfo.InvariantCulture) +
                " airborne=" + Airborne.ToString(CultureInfo.InvariantCulture) +
                " grounded=" + Grounded.ToString(CultureInfo.InvariantCulture) +
                " maxFall=" + MaximumFall.ToString("0.###", CultureInfo.InvariantCulture) +
                " maxPenetration=" + MaximumPenetration.ToString("0.###", CultureInfo.InvariantCulture) +
                " noGround=" + NoGround.ToString(CultureInfo.InvariantCulture);
        }

        public string FormatFinal()
        {
            return "World-Physics-Final: objects=" + Objects.ToString(CultureInfo.InvariantCulture) +
                " grounded=" + Grounded.ToString(CultureInfo.InvariantCulture) +
                " airborne=" + Airborne.ToString(CultureInfo.InvariantCulture) +
                " rest=" + AtRest.ToString(CultureInfo.InvariantCulture) +
                " noGround=" + NoGround.ToString(CultureInfo.InvariantCulture) +
                " landings=" + Landings.ToString(CultureInfo.InvariantCulture) +
                " snapped=" + Snapped.ToString(CultureInfo.InvariantCulture) +
                " fellTicks=" + AirborneTicks.ToString(CultureInfo.InvariantCulture) +
                " maxFall=" + MaximumFall.ToString("0.###", CultureInfo.InvariantCulture) +
                " maxFallSpeed=" + MaximumFallSpeed.ToString("0.###", CultureInfo.InvariantCulture) +
                " maxPenetration=" + MaximumPenetration.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}