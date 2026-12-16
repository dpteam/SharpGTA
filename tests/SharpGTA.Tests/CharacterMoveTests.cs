using System;
using SharpGTA.Assets;
using SharpGTA.Collision;
using SharpGTA.Data;
using SharpGTA.IO;
using SharpGTA.Mathematics;
using SharpGTA.Runtime;
using SharpGTA.World;

namespace SharpGTA.Tests
{
    /// <summary>
    /// Character movement with walls: the first player-shaped motion in the engine. A chest-high
    /// sweep must not clip COLL buildings, and the feet must follow the ground query.
    /// </summary>
    public sealed class CharacterMoveTests
    {
        [Test]
        public void WalksForwardOnFlatGround()
        {
            ModelRegistry registry;
            StaticWorld world = CreateWorld(out registry, false);

            DynamicEntity ped = SpawnPed(world, registry, Vector3.Zero);
            CharacterMoveModule module = new CharacterMoveModule(world, ped);
            module.Speed = 2.0f;

            SimulationRuntime runtime = Runtime(Forward(1.0f));
            runtime.AddModule(module);
            runtime.RunTicks(60);
            // Two seconds at two units per second.
            Assert.Near(4.0f, ped.Position.X, 0.05f);
            Assert.Near(0.0f, ped.Position.Z, 0.01f);
            Assert.Equal(0, module.CollisionHitCount);
            Assert.Near(4.0f, module.TravelledDistance, 0.05f);
        }

        [Test]
        public void StopsAtAWallInsteadOfWalkingThroughIt()
        {
            ModelRegistry registry;
            StaticWorld world = CreateWorld(out registry, true);
            DynamicEntity ped = SpawnPed(world, registry, Vector3.Zero);
            CharacterMoveModule module = new CharacterMoveModule(world, ped);
            module.Speed = 3.0f;

            SimulationRuntime runtime = Runtime(Forward(1.0f));
            runtime.AddModule(module);
            runtime.RunTicks(300000 / 10000); // four seconds: ten units of desired travel
            runtime.RunTicks(120);

            // The wall box spans x = 5..7, so the body stops one radius short of it.
            Assert.True(ped.Position.X < 5.0f, "The character walked into the wall.");
            Assert.Near(5.0f - module.Radius, ped.Position.X, 0.2f);
            Assert.True(module.CollisionHitCount > 0);
            Assert.Near(0.0f, ped.Position.Z, 0.01f);
        }

        [Test]
        public void SlidesAlongAWallDiagonalToTheMovement()
        {
            ModelRegistry registry;
            StaticWorld world = CreateWorld(out registry, true);
            DynamicEntity ped = SpawnPed(world, registry, Vector3.Zero);
            CharacterMoveModule module = new CharacterMoveModule(world, ped);
            module.Speed = 3.0f;
            // Diagonal input: the wall must stop X but let the character slide along Y.
            SimulationRuntime runtime = Runtime(new DiagonalInput());
            runtime.AddModule(module);
            runtime.RunTicks(180);

            Assert.True(ped.Position.X < 5.0f, "The character walked into the wall.");
            Assert.True(ped.Position.Y > 1.0f, "The character did not slide along the wall.");
            Assert.True(module.CollisionHitCount > 0);
        }

        [Test]
        public void SlidesAlongAFenceBuiltFromCollLines()
        {
            // A COLL model whose only primitive is a chest-high line: a fence with no box, no
            // sphere and no triangle, placed at x = 5 and running along Y.
            ModelRegistry registry;
            StaticWorld world = CreateFenceWorld(out registry);
            DynamicEntity ped = SpawnPed(world, registry, Vector3.Zero);
            CharacterMoveModule module = new CharacterMoveModule(world, ped);
            module.Speed = 3.0f;
            // Diagonal input: the line must stop X and let the body slide along Y.
            SimulationRuntime runtime = Runtime(new DiagonalInput());
            runtime.AddModule(module);
            runtime.RunTicks(180);

            Assert.True(ped.Position.X < 5.0f, "The character crossed the fence: x=" + ped.Position.X);
            Assert.True(ped.Position.Y > 1.0f, "The character did not slide along the fence: y=" + ped.Position.Y);
            Assert.True(module.CollisionHitCount > 0);
            Assert.Near(0.0f, ped.Position.Z, 0.01f);
        }

        [Test]
        public void FallsAndLandsOnTheGround()
        {
            ModelRegistry registry;
            StaticWorld world = CreateWorld(out registry, false);
            // Spawned five units above the ground box: gravity brings the body down and the ground
            // query stops it exactly on the surface.
            DynamicEntity ped = SpawnPed(world, registry, new Vector3(0.0f, 0.0f, 5.0f));
            CharacterMoveModule module = new CharacterMoveModule(world, ped);
            SimulationRuntime runtime = Runtime(new ForwardInput(0.0f, 0.0f));
            runtime.AddModule(module);

            runtime.RunTicks(5);
            Assert.False(module.IsGrounded);
            Assert.True(ped.Position.Z < 5.0f);
            Assert.True(ped.Position.Z > 0.0f);

            runtime.RunTicks(120);
            Assert.True(module.IsGrounded);
            Assert.Near(0.0f, ped.Position.Z, 0.001f);
        }

        [Test]
        public void WalksOffALedgeAndLandsOnTheLowerGround()
        {
            ModelRegistry registry;
            StaticWorld world = CreateWorld(out registry, false);
            // Upper slab ends at x = 2, lower slab sits three units below it.
            registry = new ModelRegistry(new WorldTestDefinition(GameId.III, DataSchema.III, 32));
            CollisionRepository collisions = new CollisionRepository(registry);
            collisions.Add(WorldTestAssets.CreateBoxCollision("ground", 2.0f, -1.0f, 0.0f), 0);
            collisions.Add(WorldTestAssets.CreateBoxCollision("lower", 4.0f, -4.0f, -3.0f), 0);
            registry.Bind(new IdeReader(DataSchema.III).Read(
                "objs\n1, ground, generic, 1, 100, 0\nend\n" +
                "objs\n2, lower, generic, 1, 100, 0\nend\n" +
                "peds\n7, civmale, civmale, CIVMALE, STAT_PLAYER, ped, 0\nend\n"));
            world = new StaticWorld();
            world.Bind(new IplReader(DataSchema.III).Read(
                "inst\n1, ground, 0, 0, 0, 1, 1, 1, 0, 0, 1, 1\n" +
                "2, lower, 6, 0, 0, 1, 1, 1, 0, 0, 1, 1\nend\n"),
                registry, new LoadReport());

            DynamicEntity ped = SpawnPed(world, registry, Vector3.Zero);
            CharacterMoveModule module = new CharacterMoveModule(world, ped);
            module.Speed = 2.0f;
            SimulationRuntime runtime = Runtime(Forward(1.0f));
            runtime.AddModule(module);

            runtime.RunTicks(34);
            // Just past the edge the body is airborne and already below the upper slab; the lower
            // slab is three units down, so the fall is short.
            Assert.True(ped.Position.X > 2.0f, "x=" + ped.Position.X);
            Assert.False(module.IsGrounded);
            Assert.True(ped.Position.Z < 0.0f, "z=" + ped.Position.Z);

            // The lower slab ends at x = 10, so stop checking well before the body runs off it.
            runtime.RunTicks(60);
            Assert.True(module.IsGrounded, "still falling: z=" + ped.Position.Z);
            Assert.Near(-3.0f, ped.Position.Z, 0.05f, "z=" + ped.Position.Z + " x=" + ped.Position.X);
        }

        [Test]
        public void WalksOverAKerbButNotOverALowWall()
        {
            // A 0.3 kerb is below the step band, so the body walks over it and the ground query
            // lifts the feet; a 0.6 box is above it and blocks like a wall.
            ModelRegistry kerbRegistry;
            StaticWorld kerbWorld = CreateObstacleWorld(out kerbRegistry, 0.3f);
            DynamicEntity kerbWalker = SpawnPed(kerbWorld, kerbRegistry, Vector3.Zero);
            CharacterMoveModule kerbModule = new CharacterMoveModule(kerbWorld, kerbWalker);
            kerbModule.Speed = 2.0f;
            SimulationRuntime kerbRuntime = Runtime(Forward(1.0f));
            kerbRuntime.AddModule(kerbModule);
            kerbRuntime.RunTicks(60);
            Assert.True(kerbWalker.Position.X > 2.5f, "kerb blocked the walker");
            Assert.Near(0.3f, kerbWalker.Position.Z, 0.05f);

            ModelRegistry wallRegistry;
            StaticWorld wallWorld = CreateObstacleWorld(out wallRegistry, 0.6f);
            DynamicEntity wallWalker = SpawnPed(wallWorld, wallRegistry, Vector3.Zero);
            CharacterMoveModule wallModule = new CharacterMoveModule(wallWorld, wallWalker);
            wallModule.Speed = 2.0f;
            SimulationRuntime wallRuntime = Runtime(Forward(1.0f));
            wallRuntime.AddModule(wallModule);
            wallRuntime.RunTicks(90);
            Assert.True(wallWalker.Position.X < 3.0f, "low wall did not block the walker");
            Assert.True(wallModule.CollisionHitCount > 0);
        }

        [Test]
        public void DoesNotWalkThroughAnotherActor()
        {
            ModelRegistry registry;
            StaticWorld world = CreateWorld(out registry, false);
            DynamicEntity walker = SpawnPed(world, registry, Vector3.Zero);
            DynamicEntity blocker = SpawnPed(world, registry, new Vector3(2.0f, 0.0f, 0.0f));
            CharacterMoveModule module = new CharacterMoveModule(world, walker);
            module.Speed = 2.0f;
            SimulationRuntime runtime = Runtime(Forward(1.0f));
            runtime.AddModule(module);
            runtime.RunTicks(120);
            // Body radii 0.35 + 0.4, so the walker stops about 1.25 from the other ped.
            Assert.True(walker.Position.X < 1.4f, "walked through another ped: x=" + walker.Position.X);
            Assert.True(walker.Position.X > 1.0f, "stopped too far away: x=" + walker.Position.X);
            Assert.True(module.CollisionHitCount > 0);

            // A vehicle is a wider body, so the same walk stops sooner.
            DynamicEntity car;
            Assert.True(world.TrySpawnEntity(WorldEntityKind.Vehicle, registry.Find("landstal"),
                new Vector3(4.0f, 2.0f, 0.0f), Vector3.Zero, out car));
            DynamicEntity second = SpawnPed(world, registry, new Vector3(0.0f, 2.0f, 0.0f));
            CharacterMoveModule carModule = new CharacterMoveModule(world, second);
            carModule.Speed = 2.0f;
            SimulationRuntime carRuntime = Runtime(Forward(1.0f));
            carRuntime.AddModule(carModule);
            carRuntime.RunTicks(120);
            Assert.True(second.Position.X < 2.6f, "walked into a car: x=" + second.Position.X);
            Assert.True(carModule.CollisionHitCount > 0);

            // Removing the blocker lets the walker continue; nothing is pushed or stuck.
            Assert.True(world.DespawnEntity(WorldEntityKind.Ped, blocker.Handle));
            runtime.RunTicks(120);
            Assert.True(walker.Position.X > 2.5f, "blocker removal did not free the walker");
        }

        [Test]
        public void ZeroInputKeepsTheCharacterInPlace()
        {
            ModelRegistry registry;
            StaticWorld world = CreateWorld(out registry, false);
            DynamicEntity ped = SpawnPed(world, registry, new Vector3(2.0f, 3.0f, 0.0f));
            CharacterMoveModule module = new CharacterMoveModule(world, ped);

            SimulationRuntime runtime = Runtime(new ForwardInput(0.0f, 0.0f));
            runtime.AddModule(module);
            runtime.RunTicks(60);
            Assert.Near(2.0f, ped.Position.X, 0.001f);
            Assert.Near(3.0f, ped.Position.Y, 0.001f);
            Assert.Near(0.0f, ped.Position.Z, 0.001f);
            Assert.Equal(0, module.CollisionHitCount);
        }

        [Test]
        public void MovementIsDeterministic()
        {
            string first = RunDiagonal();
            string second = RunDiagonal();
            Assert.Equal(first, second);
        }

        private static string RunDiagonal()
        {
            ModelRegistry registry;
            StaticWorld world = CreateWorld(out registry, true);
            DynamicEntity ped = SpawnPed(world, registry, Vector3.Zero);
            CharacterMoveModule module = new CharacterMoveModule(world, ped);
            module.Speed = 3.0f;
            SimulationRuntime runtime = Runtime(new DiagonalInput());
            runtime.AddModule(module);
            runtime.RunTicks(200);
            return "hits=" + module.CollisionHitCount + " x=" +
                ped.Position.X.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                " y=" + ped.Position.Y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                " hash=" + runtime.ComputeStateHash();
        }

        private static SimulationRuntime Runtime(IInputSource input)
        {
            return new SimulationRuntime(new WorldTestDefinition(GameId.III, DataSchema.III, 32),
                input, null, null);
        }

        private static IInputSource Forward(float amount)
        {
            return new ForwardInput(0.0f, amount);
        }

        private static StaticWorld CreateWorld(out ModelRegistry registry, bool withWall)
        {
            registry = new ModelRegistry(new WorldTestDefinition(GameId.III, DataSchema.III, 32));
            CollisionRepository collisions = new CollisionRepository(registry);
            collisions.Add(WorldTestAssets.CreateBoxCollision("ground", 20.0f, -1.0f, 0.0f), 0);
            if (withWall)
            {
                // Chest-high wall at x = 6, two units thick, forty long: long enough that a
                // diagonal walker cannot round its end and escape the test.
                collisions.Add(CreateWallCollision("wall", 1.0f, 20.0f, -1.0f, 4.0f), 0);
            }
            registry.Bind(new IdeReader(DataSchema.III).Read(
                "objs\n1, ground, generic, 1, 100, 0\nend\n" +
                "objs\n10, wall, generic, 1, 100, 0\nend\n" +
                "cars\n20, landstal, landstal, car, LANDSTAL, LANDSTAL, normal, 10, 0, 1a, 0, 1.0\nend\n"));
            StaticWorld world = new StaticWorld();
            world.Bind(new IplReader(DataSchema.III).Read(
                "inst\n1, ground, 0, 0, 0, 1, 1, 1, 0, 0, 1, 1\n" +
                "10, wall, 6, 0, 0, 1, 1, 1, 0, 0, 1, 1\nend\n"),
                registry, new LoadReport());
            return world;
        }

        /// <summary>
        /// Ground plus a fence at x = 5 that exists only as one COLL line segment, chest-high and
        /// forty units long, so a diagonal walker cannot round its end either.
        /// </summary>
        private static StaticWorld CreateFenceWorld(out ModelRegistry registry)
        {
            registry = new ModelRegistry(new WorldTestDefinition(GameId.III, DataSchema.III, 32));
            CollisionRepository collisions = new CollisionRepository(registry);
            collisions.Add(WorldTestAssets.CreateBoxCollision("ground", 20.0f, -1.0f, 0.0f), 0);
            collisions.Add(WorldTestAssets.CreateLineCollision("fence",
                new Vector3(0.0f, -20.0f, 1.0f), new Vector3(0.0f, 20.0f, 1.0f)), 0);
            registry.Bind(new IdeReader(DataSchema.III).Read(
                "objs\n1, ground, generic, 1, 100, 0\nend\n" +
                "objs\n12, fence, generic, 1, 100, 0\nend\n"));
            StaticWorld world = new StaticWorld();
            world.Bind(new IplReader(DataSchema.III).Read(
                "inst\n1, ground, 0, 0, 0, 1, 1, 1, 0, 0, 1, 1\n" +
                "12, fence, 5, 0, 0, 1, 1, 1, 0, 0, 1, 1\nend\n"),
                registry, new LoadReport());
            return world;
        }

        /// <summary>Ground plus one long obstacle at x = 3..5 whose top is `top` above the ground.</summary>
        private static StaticWorld CreateObstacleWorld(out ModelRegistry registry, float top)
        {
            registry = new ModelRegistry(new WorldTestDefinition(GameId.III, DataSchema.III, 32));
            CollisionRepository collisions = new CollisionRepository(registry);
            collisions.Add(WorldTestAssets.CreateBoxCollision("ground", 20.0f, -1.0f, 0.0f), 0);
            collisions.Add(CreateWallCollision("kerb", 1.0f, 10.0f, -1.0f, top), 0);
            registry.Bind(new IdeReader(DataSchema.III).Read(
                "objs\n1, ground, generic, 1, 100, 0\nend\n" +
                "objs\n11, kerb, generic, 1, 100, 0\nend\n"));
            StaticWorld world = new StaticWorld();
            world.Bind(new IplReader(DataSchema.III).Read(
                "inst\n1, ground, 0, 0, 0, 1, 1, 1, 0, 0, 1, 1\n" +
                "11, kerb, 4, 0, 0, 1, 1, 1, 0, 0, 1, 1\nend\n"),
                registry, new LoadReport());
            return world;
        }

        /// <summary>One COLL file with a single box model; X and Y extents differ.</summary>
        private static byte[] CreateWallCollision(string modelName, float halfX, float halfY,
            float minimumZ, float maximumZ)
        {
            using (System.IO.MemoryStream stream = new System.IO.MemoryStream())
            {
                System.IO.BinaryWriter writer = new System.IO.BinaryWriter(stream);
                writer.Write(0x4C4C4F43u);
                writer.Write(0u);
                byte[] name = new byte[24];
                for (int i = 0; i < modelName.Length && i < name.Length; i++)
                    name[i] = (byte)modelName[i];
                writer.Write(name);
                Vector3 maximum = new Vector3(halfX, halfY, maximumZ);
                Vector3 minimum = new Vector3(-halfX, -halfY, minimumZ);
                float radius = maximum.Length();
                writer.Write(radius);
                WriteVector(writer, Vector3.Zero);
                WriteVector(writer, minimum);
                WriteVector(writer, maximum);
                writer.Write(0);
                writer.Write(0);
                writer.Write(1);
                WriteVector(writer, minimum);
                WriteVector(writer, maximum);
                writer.Write((byte)17);
                writer.Write((byte)3);
                writer.Write((ushort)0);
                writer.Write(0);
                writer.Write(0);
                long end = stream.Position;
                stream.Position = 4;
                writer.Write((uint)(end - 8));
                writer.Flush();
                return stream.ToArray();
            }
        }

        private static void WriteVector(System.IO.BinaryWriter writer, Vector3 value)
        {
            writer.Write(value.X);
            writer.Write(value.Y);
            writer.Write(value.Z);
        }

        private static DynamicEntity SpawnPed(StaticWorld world, ModelRegistry registry,
            Vector3 position)
        {
            // The world fixtures either bind the ped record themselves or leave it to us.
            if (registry.Find("civmale") == null)
            {
                registry.Bind(new IdeReader(DataSchema.III).Read(
                    "peds\n7, civmale, civmale, CIVMALE, STAT_PLAYER, ped, 0\nend\n"));
            }
            DynamicEntity entity;
            Assert.True(world.TrySpawnEntity(WorldEntityKind.Ped, registry.Find("civmale"),
                position, Vector3.Zero, out entity));
            return entity;
        }

        /// <summary>Scripted input: `MoveX` strafes, `MoveY` walks forward.</summary>
        private sealed class ForwardInput : IInputSource
        {
            private readonly float strafe;
            private readonly float forward;

            internal ForwardInput(float strafe, float forward)
            {
                this.strafe = strafe;
                this.forward = forward;
            }

            public InputFrame ReadInput(ulong tick)
            {
                InputFrame frame = new InputFrame();
                frame.MoveX = strafe;
                frame.MoveY = forward;
                return frame;
            }
        }

        private sealed class DiagonalInput : IInputSource
        {
            public InputFrame ReadInput(ulong tick)
            {
                InputFrame frame = new InputFrame();
                frame.MoveX = 1.0f;
                frame.MoveY = 1.0f;
                return frame;
            }
        }
    }
}