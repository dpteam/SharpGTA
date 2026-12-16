using System;
using System.Globalization;
using SharpGTA.Assets;
using SharpGTA.Collision;
using SharpGTA.Data;
using SharpGTA.Mathematics;
using SharpGTA.Runtime;
using SharpGTA.World;

namespace SharpGTA.Tests
{
    /// <summary>
    /// Vertical physics for gameplay objects: objects spawned by `--spawn N` must fall and settle
    /// on the static COLL surface instead of hanging in the air, and the module must not touch
    /// the horizontal linear integrator or any entity it was not asked to own.
    /// </summary>
    public sealed class ObjectPhysicsTests
    {
        [Test]
        public void ObjectFallsFromHeightAndStopsOnTheGround()
        {
            ModelRegistry registry;
            StaticWorld world = CreateWorld(out registry);
            DynamicEntity entity = SpawnObject(world, registry, new Vector3(0.0f, 0.0f, 5.0f),
                new Vector3(1.0f, 0.5f, 0.0f));
            ObjectPhysicsModule module = new ObjectPhysicsModule(world);
            SimulationRuntime runtime = Runtime();
            runtime.AddModule(new DynamicEntityModule(world));
            runtime.AddModule(module);

            runtime.RunTicks(10);
            Assert.False(module.IsGrounded(entity), "z=" + entity.Position.Z);
            Assert.True(entity.Position.Z < 5.0f, "the object did not move down");
            Assert.True(entity.Position.Z > 0.0f, "the object is already below the ground");

            runtime.RunTicks(110);
            Assert.True(module.IsGrounded(entity), "still falling: z=" + entity.Position.Z);
            Assert.True(module.IsAtRest(entity), "the landed object is not at rest");
            Assert.Near(0.0f, entity.Position.Z, 0.001f);
            Assert.Equal(0.0f, module.GetVerticalSpeed(entity));
            // The vertical module owns Z only: four seconds of horizontal drift at 1 u/s.
            Assert.Near(4.0f, entity.Position.X, 0.05f);
            Assert.Near(2.0f, entity.Position.Y, 0.05f);

            ObjectPhysicsReport report = module.GetReport();
            Assert.Equal(1, report.Objects);
            Assert.Equal(1, report.Grounded);
            Assert.Equal(0, report.Airborne);
            Assert.Equal(1, report.AtRest);
            Assert.Equal(0, report.NoGround);
            Assert.Equal(1, report.Landings);
            Assert.True(report.AirborneTicks > 0, "a fall was not counted");
            Assert.True(report.MaximumFall > 4.5f, "maxFall=" + report.MaximumFall);
            Assert.True(report.MaximumFallSpeed > 0.0f);
            // A surface hit is resolved by snapping, so nothing is ever left inside the ground.
            Assert.Near(0.0f, report.MaximumPenetration, 0.0001f);
        }

        [Test]
        public void ObjectOnTheGroundDoesNotJitterOrSink()
        {
            ModelRegistry registry;
            StaticWorld world = CreateWorld(out registry);
            DynamicEntity entity = SpawnObject(world, registry, Vector3.Zero, Vector3.Zero);
            ObjectPhysicsModule module = new ObjectPhysicsModule(world);
            SimulationRuntime runtime = Runtime();
            runtime.AddModule(new DynamicEntityModule(world));
            runtime.AddModule(module);

            runtime.RunTicks(300);
            // Bit-exact: gravity plus the landing damper must not leave a one-tick flicker
            // between airborne and grounded, which would also change the state hash every tick.
            Assert.Equal(0.0f, entity.Position.Z);
            Assert.True(module.IsGrounded(entity));
            Assert.True(module.IsAtRest(entity));
            Assert.Equal(0, world.SectorMoves);

            ObjectPhysicsReport report = module.GetReport();
            Assert.Equal(1, report.Grounded);
            Assert.Equal(0, report.Airborne);
            Assert.Equal(0, report.Landings);
            Assert.Equal(0, report.AirborneTicks);
            Assert.Near(0.0f, report.MaximumFall, 0.0001f);
            Assert.Near(0.0f, report.MaximumPenetration, 0.0001f);
        }

        [Test]
        public void ObjectOverTheVoidFallsToTheSafetyFloorAndFlagsNoGround()
        {
            ModelRegistry registry;
            StaticWorld world = CreateWorld(out registry);
            // Five hundred units away from the only COLL slab: nothing to land on.
            DynamicEntity entity = SpawnObject(world, registry, new Vector3(500.0f, 500.0f, 0.0f),
                Vector3.Zero);
            ObjectPhysicsModule module = new ObjectPhysicsModule(world);
            SimulationRuntime runtime = Runtime();
            runtime.AddModule(new DynamicEntityModule(world));
            runtime.AddModule(module);

            runtime.RunTicks(300);
            Assert.False(module.HasGround(entity), "the void was reported as ground");
            Assert.False(module.IsGrounded(entity));
            // There is no water plane yet, so the fall stops at a safety floor instead of
            // running to -infinity.
            Assert.Near(-100.0f, entity.Position.Z, 0.001f);
            Assert.Equal(0.0f, module.GetVerticalSpeed(entity));

            ObjectPhysicsReport report = module.GetReport();
            Assert.Equal(1, report.Objects);
            Assert.Equal(0, report.Grounded);
            Assert.Equal(1, report.Airborne);
            Assert.Equal(1, report.NoGround);
            Assert.Equal(0, report.Landings);
            Assert.True(report.AirborneTicks > 0);
            Assert.True(report.MaximumFall > 99.0f, "maxFall=" + report.MaximumFall);
            Assert.Near(0.0f, report.MaximumPenetration, 0.0001f);
        }

        [Test]
        public void ObjectSpawnedInsideTheTerrainIsPlacedOnTheSurface()
        {
            ModelRegistry registry;
            StaticWorld world = CreateWorld(out registry);
            // The `--spawn-objects` plane is a raw Z, so an object can start below the surface.
            // Creation pushes it out of the world once instead of letting it fall through the map.
            DynamicEntity entity = SpawnObject(world, registry, new Vector3(0.0f, 0.0f, -2.0f),
                Vector3.Zero);
            ObjectPhysicsModule module = new ObjectPhysicsModule(world);
            SimulationRuntime runtime = Runtime();
            runtime.AddModule(new DynamicEntityModule(world));
            runtime.AddModule(module);

            runtime.RunTicks(60);
            Assert.Near(0.0f, entity.Position.Z, 0.001f, "z=" + entity.Position.Z);
            Assert.True(module.IsAtRest(entity));
            ObjectPhysicsReport report = module.GetReport();
            Assert.Equal(1, report.Snapped);
            Assert.Equal(1, report.Grounded);
            Assert.Equal(0, report.Airborne);
            Assert.Equal(0, report.Landings);
            Assert.Equal(0, report.NoGround);
            Assert.Near(0.0f, report.MaximumPenetration, 0.0001f);
        }

        [Test]
        public void ObjectPhysicsIsDeterministic()
        {
            Assert.Equal(RunScenario(), RunScenario());
        }

        [Test]
        public void DisabledModuleLeavesLinearDynamicsAlone()
        {
            ModelRegistry registry;
            StaticWorld world = CreateWorld(out registry);
            // The pre-physics behaviour of --spawn-objects: linear drift on all three axes,
            // velocity untouched, no ground query at all.
            DynamicEntity entity = SpawnObject(world, registry, new Vector3(0.0f, 0.0f, 5.0f),
                new Vector3(1.0f, 0.5f, 0.75f));
            SimulationRuntime runtime = Runtime();
            runtime.AddModule(new DynamicEntityModule(world));

            runtime.RunTicks(30);
            Assert.Equal(0.75f, entity.Velocity.Z);
            Assert.Near(5.75f, entity.Position.Z, 0.001f);

            // Same spawn with the module: only Z changes, the horizontal speed is identical.
            ModelRegistry physicsRegistry;
            StaticWorld physicsWorld = CreateWorld(out physicsRegistry);
            DynamicEntity falling = SpawnObject(physicsWorld, physicsRegistry,
                new Vector3(0.0f, 0.0f, 5.0f), new Vector3(1.0f, 0.5f, 0.0f));
            ObjectPhysicsModule module = new ObjectPhysicsModule(physicsWorld);
            SimulationRuntime physicsRuntime = Runtime();
            physicsRuntime.AddModule(new DynamicEntityModule(physicsWorld));
            physicsRuntime.AddModule(module);

            physicsRuntime.RunTicks(30);
            Assert.True(falling.Position.Z < entity.Position.Z,
                "physics did not make the object fall: z=" + falling.Position.Z);
            Assert.Near(1.0f, falling.Position.X, 0.05f);
            Assert.Near(0.5f, falling.Position.Y, 0.05f);
            Assert.Equal(1.0f, falling.Velocity.X);
            Assert.Equal(0.5f, falling.Velocity.Y);
            // The vertical axis belongs to the module, so the linear integrator cannot
            // integrate the same speed a second time.
            Assert.Equal(0.0f, falling.Velocity.Z);
            Assert.Equal(0, module.GetReport().Airborne);
        }

        [Test]
        public void PedsAreOnlyTrackedWhenAsked()
        {
            // Spawned objects are picked up automatically; a ped keeps the plain linear
            // integrator until Track is called, so peds' gameplay motion is not hijacked.
            ModelRegistry untrackedRegistry;
            StaticWorld untrackedWorld = CreateWorld(out untrackedRegistry);
            DynamicEntity untracked = SpawnEntity(untrackedWorld, untrackedRegistry,
                WorldEntityKind.Ped, new Vector3(0.0f, 0.0f, 5.0f), new Vector3(0.0f, 0.0f, 0.75f));
            ObjectPhysicsModule untrackedModule = new ObjectPhysicsModule(untrackedWorld);
            SimulationRuntime untrackedRuntime = Runtime();
            untrackedRuntime.AddModule(new DynamicEntityModule(untrackedWorld));
            untrackedRuntime.AddModule(untrackedModule);

            untrackedRuntime.RunTicks(30);
            Assert.Near(5.75f, untracked.Position.Z, 0.001f);
            Assert.Equal(0, untrackedModule.GetReport().Objects);

            ModelRegistry trackedRegistry;
            StaticWorld trackedWorld = CreateWorld(out trackedRegistry);
            DynamicEntity tracked = SpawnEntity(trackedWorld, trackedRegistry,
                WorldEntityKind.Ped, new Vector3(0.0f, 0.0f, 5.0f), Vector3.Zero);
            ObjectPhysicsModule trackedModule = new ObjectPhysicsModule(trackedWorld);
            trackedModule.Track(tracked);
            SimulationRuntime trackedRuntime = Runtime();
            trackedRuntime.AddModule(new DynamicEntityModule(trackedWorld));
            trackedRuntime.AddModule(trackedModule);

            trackedRuntime.RunTicks(120);
            Assert.True(trackedModule.IsGrounded(tracked), "tracked ped did not land");
            Assert.Near(0.0f, tracked.Position.Z, 0.001f);
            Assert.Equal(1, trackedModule.GetReport().Objects);
        }

        /// <summary>Two falling objects and one on the ground, hashed and reported.</summary>
        private static string RunScenario()
        {
            ModelRegistry registry;
            StaticWorld world = CreateWorld(out registry);
            DynamicEntity falling = SpawnObject(world, registry, new Vector3(0.0f, 0.0f, 5.0f),
                new Vector3(1.0f, 0.5f, 0.0f));
            DynamicEntity resting = SpawnObject(world, registry, new Vector3(3.0f, 0.0f, 0.0f),
                Vector3.Zero);
            DynamicEntity voidFaller = SpawnObject(world, registry, new Vector3(500.0f, 500.0f, 0.0f),
                Vector3.Zero);
            ObjectPhysicsModule module = new ObjectPhysicsModule(world);
            SimulationRuntime runtime = Runtime();
            runtime.AddModule(new DynamicEntityModule(world));
            runtime.AddModule(module);

            runtime.RunTicks(200);
            ObjectPhysicsReport report = module.GetReport();
            return "falling=" + Position(falling) + " resting=" + Position(resting) +
                " void=" + Position(voidFaller) + " " + report.Format() + " " + report.FormatFinal() +
                " hash=" + runtime.ComputeStateHash();
        }

        private static string Position(DynamicEntity entity)
        {
            return "(" + entity.Position.X.ToString("0.###", CultureInfo.InvariantCulture) + "," +
                entity.Position.Y.ToString("0.###", CultureInfo.InvariantCulture) + "," +
                entity.Position.Z.ToString("0.###", CultureInfo.InvariantCulture) + ")";
        }

        private static SimulationRuntime Runtime()
        {
            return new SimulationRuntime(new WorldTestDefinition(GameId.III, DataSchema.III, 32));
        }

        private static DynamicEntity SpawnObject(StaticWorld world, ModelRegistry registry,
            Vector3 position, Vector3 velocity)
        {
            return SpawnEntity(world, registry, WorldEntityKind.Object, position, velocity);
        }

        private static DynamicEntity SpawnEntity(StaticWorld world, ModelRegistry registry,
            WorldEntityKind kind, Vector3 position, Vector3 velocity)
        {
            DynamicEntity entity;
            Assert.True(world.TrySpawnEntity(kind, registry.Find("ground"), position, velocity,
                out entity));
            return entity;
        }

        /// <summary>Flat COLL slab: forty units across, top surface exactly at z = 0.</summary>
        private static StaticWorld CreateWorld(out ModelRegistry registry)
        {
            registry = new ModelRegistry(new WorldTestDefinition(GameId.III, DataSchema.III, 32));
            CollisionRepository collisions = new CollisionRepository(registry);
            collisions.Add(WorldTestAssets.CreateBoxCollision("ground", 20.0f, -1.0f, 0.0f), 0);
            registry.Bind(new IdeReader(DataSchema.III).Read(
                "objs\n1, ground, generic, 1, 100, 0\nend\n"));
            StaticWorld world = new StaticWorld();
            world.Bind(new IplReader(DataSchema.III).Read(
                "inst\n1, ground, 0, 0, 0, 1, 1, 1, 0, 0, 1, 1\nend\n"),
                registry, new LoadReport());
            return world;
        }
    }
}