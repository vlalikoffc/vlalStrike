using System.Numerics;
using VlalStrike.Server;
using VlalStrike.Shared;

namespace VlalStrike.Tests;

/// <summary>
/// Server-side behaviour of the shipped movement path: the shared motor
/// (shared/MoveSim.cs) running against the real collision adapter
/// (server/ServerCollisionWorld.cs) and a BVH built from triangles, which is
/// exactly what the game does on the exported Unity geometry. These tests
/// assert what a player feels — walking speed, jump height, bunny-hop abuse,
/// stairs, standing height, walls — not that a method was called.
/// </summary>
internal static class MovementTests
{
    private const float Step = MoveConfig.FixedStep;

    public static void Register()
    {
        Program.AddTest(("server move: walk speed matches the client and stopping takes the client's time", ServerWalkSpeed));
        Program.AddTest(("server move: jump peak and air time match the client curve", ServerJump));
        Program.AddTest(("server move: holding jump for 2 s gives exactly one jump", ServerNoBunnyHop));
        Program.AddTest(("server move: a 0.28 m step is climbed, a 0.5 m ledge is not", ServerStepUp));
        Program.AddTest(("server move: standing rest is one skin width above the floor", ServerGroundSkin));
        Program.AddTest(("server move: a wall stops the capsule at its radius", ServerWall));
        Program.AddTest(("server move: a 30 Hz tick moves the same distance as 50 Hz", ServerTickRateIndependent));
        Program.AddTest(("server room: queued-input movement stays stable at 30 Hz and 50 Hz", RoomTickRateIndependent));
        Program.AddTest(("server room: bursty queued input preserves movement under packet jitter", RoomInputJitterIndependent));
        Program.AddTest(("server room: a jump tap survives press and release in one input batch", RoomBatchedJumpTap));
        Program.AddTest(("server room: legal jump and elevated-step traversal do not reduce trust", RoomVerticalPhysicsKeepsTrust));
        Program.AddTest(("server room: diagonal maximum input and held jump remain server-bounded", RoomDiagonalInputAndHeldJumpStayBounded));
        Program.AddTest(("server input: an impossible sequence jump is dropped without poisoning the session", InputSequenceJumpCannotPoisonQueue));
    }

    private static MoveConfig Config() => MoveConfig.CreateDefault();

    private static MoveInput Input(float moveX = 0f, float moveZ = 0f, bool jump = false, float yaw = 0f)
    {
        return new MoveInput
        {
            MoveX = moveX,
            MoveZ = moveZ,
            Buttons = jump ? MoveButtons.Jump : MoveButtons.None,
            Yaw = yaw,
            Pitch = 0f,
            Dt = Step,
        };
    }

    private static void Run(ServerCollisionWorld world, ref MoveState state, MoveInput input, float seconds,
        float mass = 0.022f)
    {
        MoveConfig cfg = Config();
        int count = Math.Max(1, (int)MathF.Round(seconds / Step));
        for (int i = 0; i < count; i++)
            MoveSim.Step(ref state, in input, in cfg, mass, false, world);
    }

    private static MoveState Spawn(Vector3 feet)
    {
        MoveState st = MoveState.Create(feet);
        st.Grounded = true;
        st.HadGround = true;
        st.GroundNormal = Vector3.UnitY;
        return st;
    }

    // ------------------------------------------------------------------ tests

    private static void ServerWalkSpeed()
    {
        MapData map = Builder.Flat();
        ServerCollisionWorld world = new(map);
        MoveState st = Spawn(new Vector3(0f, 0.08f, -6f));

        // 1 s to reach terminal speed, then measure the next second.
        Run(world, ref st, Input(0f, 1f), 1f);
        Vector3 mark = st.Position;
        Run(world, ref st, Input(0f, 1f), 1f);
        float speed = (st.Position - mark).Length() / 1f;

        Check.Near(5.58f, speed, 0.12f, "AK-47 walking speed on the server");
        Check.True(st.Grounded, "the capsule stays on the floor while walking");

        // Releasing the stick must decay like the client, not stop dead and
        // not keep gliding: the client's damping is 0.17 per 20 ms step.
        Vector3 stopMark = st.Position;
        Run(world, ref st, Input(), 1f);
        float slide = (st.Position - stopMark).Length();
        Check.True(slide < 1.0f, $"after release the body coasts {slide:F2} m, not further");
    }

    private static void ServerJump()
    {
        MapData map = Builder.Flat();
        ServerCollisionWorld world = new(map);
        MoveState st = Spawn(new Vector3(0f, 0.08f, 0f));
        MoveConfig cfg = Config();

        float restY = st.Position.Y;
        float peak = restY;
        int airSteps = 0;
        bool wasGrounded = true;

        // Tap jump once, then idle: the client's jump is a single impulse.
        for (int i = 0; i < 100; i++)
        {
            MoveInput input = Input(jump: i == 0);
            MoveSim.Step(ref st, in input, in cfg, 0.022f, false, world);
            peak = MathF.Max(peak, st.Position.Y);
            if (!st.Grounded) airSteps++;
            else if (!wasGrounded && i > 5) break;
            wasGrounded = st.Grounded;
        }

        Check.Near(0.859f, peak - restY, 0.08f, "jump peak above the floor");
        Check.Near(0.52f, airSteps * Step, 0.08f, "air time of one jump");
    }

    private static void ServerNoBunnyHop()
    {
        MapData map = Builder.Flat();
        ServerCollisionWorld world = new(map);
        MoveState st = Spawn(new Vector3(0f, 0.08f, 0f));

        int jumps = 0;
        bool wasGrounded = st.Grounded;
        for (int i = 0; i < 100; i++)   // 2 s of holding the button
        {
            MoveInput input = Input(jump: true);
            MoveConfig held = Config();
            MoveSim.Step(ref st, in input, in held, 0.022f, false, world);
            if (wasGrounded && !st.Grounded) jumps++;
            wasGrounded = st.Grounded;
        }

        Check.Eq(1, jumps, "jumps started while the button was held for 2 s");
        Check.True(st.Grounded, "the body is back on the floor at the end");
    }

    private static void ServerStepUp()
    {
        ServerCollisionWorld low = new(Builder.Stair(0.28f));
        MoveState st = Spawn(new Vector3(0f, 0.08f, 0f));
        Run(low, ref st, Input(0f, 1f), 2f);
        Check.True(st.Position.Y > 0.25f, $"a 0.28 m step is climbed (y={st.Position.Y:F2})");

        ServerCollisionWorld high = new(Builder.Stair(0.5f));
        MoveState blocked = Spawn(new Vector3(0f, 0.08f, 0f));
        Run(high, ref blocked, Input(0f, 1f), 2f);
        Check.True(blocked.Position.Y < 0.2f, $"a 0.5 m ledge is not climbed (y={blocked.Position.Y:F2})");
        Check.True(blocked.Position.Z < 2.2f, "the capsule is stopped by the ledge, not inside it");
    }

    private static void ServerGroundSkin()
    {
        MapData map = Builder.Flat();
        ServerCollisionWorld world = new(map);
        MoveState st = Spawn(new Vector3(0f, 2f, 0f));

        Run(world, ref st, Input(), 2f);
        Check.True(st.Grounded, "the falling body lands");
        Check.Near(0.08f, st.Position.Y, 0.03f, "rest height above the floor (Unity skin width)");
    }

    private static void ServerWall()
    {
        MapData map = Builder.Wall();
        ServerCollisionWorld world = new(map);
        MoveState st = Spawn(new Vector3(0f, 0.08f, 0f));

        Run(world, ref st, Input(0f, 1f), 3f);
        // The wall sits at z = 5; the capsule is 0.375 wide, so it must stop
        // short of it by its radius and never pass through.
        Check.True(st.Position.Z <= 5f - 0.34f, $"the capsule stops at z={st.Position.Z:F2}, wall at 5");
        Check.True(st.Position.Z > 4.4f, "the capsule reaches the wall instead of stopping in air");
    }

    private static void ServerTickRateIndependent()
    {
        // 2 s of walking simulated at 50 Hz and at 30 Hz must agree: the body
        // advances on the client's fixed step, not on the tick rate.
        MapData map = Builder.Flat();
        ServerCollisionWorld world = new(map);

        MoveState fast = Spawn(new Vector3(0f, 0.08f, -6f));
        Run(world, ref fast, Input(0f, 1f), 2f);

        // A 30 Hz server adds 33.3 ms per tick and simulates whole 20 ms steps,
        // carrying the remainder, so both runs execute the same 100 steps.
        MoveState slow = Spawn(new Vector3(0f, 0.08f, -6f));
        double carry = 0;
        for (int tick = 0; tick < 60; tick++)
        {
            carry += 1.0 / 30.0;
            while (carry >= Step)
            {
                Run(world, ref slow, Input(0f, 1f), Step);
                carry -= Step;
            }
        }

        float difference = MathF.Abs(fast.Position.Z - slow.Position.Z);
        Check.True(difference < 0.12f, $"30 Hz and 50 Hz paths differ by {difference:F3} m");
    }

    private static void RoomTickRateIndependent()
    {
        float at30Hz = SimulateRoomAtRate(30);
        float at50Hz = SimulateRoomAtRate(50);

        Check.True(at30Hz > 1f && at50Hz > 1f, "both room tick rates move the player");
        Check.True(MathF.Abs(at30Hz - at50Hz) < 0.15f,
            $"room integration differs by {MathF.Abs(at30Hz - at50Hz):F3} m (30 Hz={at30Hz:F3}, 50 Hz={at50Hz:F3})");
    }

    private static void RoomBatchedJumpTap()
    {
        using Arena arena = new(GameMode.Tdm, Builder.Flat());
        Player player = arena.P;
        PlayerInputQueue queue = PlayerInputs.GetOrCreate(player.Id);
        queue.Reset();

        try
        {
            // Isolate batching from spawn/ground-acquisition timing.
            player.Motor.Position = player.Position;
            player.Motor.Grounded = true;
            player.Motor.HadGround = true;
            player.Motor.GroundNormal = Vector3.UnitY;
            player.Motor.GroundAngle = 0f;
            player.Grounded = true;

            Vector3 start = player.Position;
            queue.BeginTick();
            Check.Eq(InputAccept.Accepted,
                queue.Enqueue(1, 1, 0f, 0f, player.Yaw, player.Pitch, Protocol.BtnJump),
                "jump press frame is accepted");
            Check.Eq(InputAccept.Accepted,
                queue.Enqueue(2, 1, 0f, 0f, player.Yaw, player.Pitch, 0),
                "jump release frame is accepted");

            // At 30 Hz both client frames are drained before one 20 ms step.
            arena.Step(1f / 30f, 1f / 30f);

            Check.True(player.Position.Y > start.Y + 0.08f,
                $"batched jump tap produces upward movement (delta={player.Position.Y - start.Y:F3} m)");
            Check.True(!player.Motor.JumpDone,
                "the motor records the jump even though the final button state is released");
            Check.True(!player.PendingJumpPress, "the queued jump edge is consumed exactly once");
            Check.Eq(100, player.AntiCheat.TrustScore,
                "a legitimate queued jump does not reduce anti-cheat trust");
        }
        finally
        {
            PlayerInputs.Remove(player.Id);
        }
    }

    private static void RoomVerticalPhysicsKeepsTrust()
    {
        using Arena arena = new(GameMode.Tdm, Builder.Stair(0.28f));
        Player player = arena.P;
        PlayerInputQueue queue = PlayerInputs.GetOrCreate(player.Id);
        queue.Reset();

        try
        {
            // Exercise the real room/motor path, including a jump and a legal
            // low step. These vertical transitions are server-simulated and
            // must not be interpreted as a speed or trust violation.
            player.Position = new Vector3(0f, 0.08f, 0f);
            player.Motor = MoveState.Create(player.Position);
            player.Motor.Grounded = true;
            player.Motor.HadGround = true;
            player.Motor.GroundNormal = Vector3.UnitY;
            player.Motor.GroundAngle = 0f;
            player.Grounded = true;
            player.Yaw = 0f;

            uint sequence = 0;
            for (int tick = 0; tick < 125; tick++)
            {
                queue.BeginTick();
                byte buttons = tick == 0 ? Protocol.BtnJump : (byte)0;
                Check.Eq(InputAccept.Accepted,
                    queue.Enqueue(++sequence, 1, 0f, 1f, 0f, 0f, buttons),
                    "server accepts the ordered movement frame");

                arena.Step(1f / 50f, 1f / 50f);
            }

            Check.True(player.Position.Z > 3f,
                $"server motor traverses the low step (z={player.Position.Z:F2})");
            Check.True(float.IsFinite(player.Position.Y),
                "jump and step traversal keep vertical position finite");
            Check.Eq(AntiCheatProfile.InitialTrust, player.AntiCheat.TrustScore,
                "legal jump and elevated-step traversal do not reduce trust");
        }
        finally
        {
            PlayerInputs.Remove(player.Id);
        }
    }

    private static void InputSequenceJumpCannotPoisonQueue()
    {
        PlayerInputQueue queue = new();
        Check.Eq(InputAccept.Accepted,
            queue.Enqueue(1, 1, 0f, 0f, 0f, 0f, 0),
            "the initial ordered frame is accepted");

        Check.Eq(InputAccept.SequenceJump,
            queue.Enqueue(uint.MaxValue, 1, 0f, 0f, 0f, 0f, 0),
            "an implausible forward sequence jump is rejected");
        Check.Eq((uint)1, queue.LastAccepted,
            "a rejected sequence jump must not advance the accepted sequence");
        Check.Eq(InputAccept.Accepted,
            queue.Enqueue(2, 1, 0f, 0f, 0f, 0f, 0),
            "the next legitimate frame remains acceptable");
        Check.Eq((long)1, queue.DroppedSequenceJump,
            "the sequence-jump diagnostic counter increments exactly once");
        Check.Eq((long)1, queue.DroppedTotal,
            "the aggregate drop counter includes sequence jumps");
    }


    private static void RoomDiagonalInputAndHeldJumpStayBounded()
    {
        using Arena arena = new(GameMode.Tdm, Builder.Flat());
        Player player = arena.P;
        PlayerInputQueue queue = PlayerInputs.GetOrCreate(player.Id);
        queue.Reset();

        try
        {
            // Start from a known grounded motor state, then drive the actual
            // Room -> input queue -> shared motor path with diagonal full-scale
            // controls and a continuously held jump button.
            player.Position = new Vector3(0f, 0.08f, 0f);
            player.Motor = MoveState.Create(player.Position);
            player.Motor.Grounded = true;
            player.Motor.HadGround = true;
            player.Motor.GroundNormal = Vector3.UnitY;
            player.Motor.GroundAngle = 0f;
            player.Grounded = true;

            uint sequence = 0;
            for (int tick = 0; tick < 125; tick++)
            {
                queue.BeginTick();
                Check.Eq(InputAccept.Accepted,
                    queue.Enqueue(++sequence, 1, 4f, 4f, 0f, 0f, Protocol.BtnJump),
                    "server accepts bounded diagonal movement input");

                arena.Step(1f / 50f, 1f / 50f);

                float horizontal = MathF.Sqrt(
                    player.Velocity.X * player.Velocity.X +
                    player.Velocity.Z * player.Velocity.Z);
                Check.True(float.IsFinite(horizontal) && horizontal <= 9.01f,
                    $"server motor keeps horizontal speed bounded (speed={horizontal:F3} m/s)");
                Check.True(float.IsFinite(player.Position.Y),
                    "held jump keeps vertical position finite");
            }

            Check.True(player.Grounded,
                "holding jump cannot repeatedly launch the player after the initial jump");
            Check.Eq(AntiCheatProfile.InitialTrust, player.AntiCheat.TrustScore,
                "legal diagonal input and a held jump do not reduce trust");
        }
        finally
        {
            PlayerInputs.Remove(player.Id);
        }
    }

    private static void RoomInputJitterIndependent()
    {
        foreach (int tickRate in new[] { 30, 50 })
        {
            float regular = SimulateRoomAtRate(tickRate);
            float bursty = SimulateRoomWithInputBursts(tickRate);
            float difference = MathF.Abs(regular - bursty);
            Check.True(difference < 0.15f,
                $"{tickRate} Hz burst delivery differs by {difference:F3} m (regular={regular:F3}, bursty={bursty:F3})");
        }
    }

    private static float SimulateRoomWithInputBursts(int tickRate)
    {
        using Arena arena = new(GameMode.Tdm, Builder.Flat());
        Player player = arena.P;
        PlayerInputQueue queue = PlayerInputs.GetOrCreate(player.Id);
        queue.Reset();

        try
        {
            Vector3 start = player.Position;
            uint sequence = 0;
            int burstEveryTicks = tickRate == 30 ? 2 : 5;
            int framesPerBurst = burstEveryTicks * 60 / tickRate;

            // Deliver the same 60 Hz continuous input in ordered bursts:
            // 30 Hz: four frames every two ticks; 50 Hz: six every five.
            // This models packet batching/jitter without reordering sequence IDs.
            for (int tick = 0; tick < tickRate * 2; tick++)
            {
                queue.BeginTick();
                if (tick % burstEveryTicks == 0)
                {
                    for (int i = 0; i < framesPerBurst; i++)
                    {
                        InputAccept accepted = queue.Enqueue(++sequence, 1, 0f, 1f, 0f, 0f, 0);
                        Check.Eq(InputAccept.Accepted, accepted, "ordered burst frame is accepted");
                    }
                }

                float dt = 1f / tickRate;
                arena.Step(dt, dt);
            }

            Check.Eq((uint)120, sequence, "all two seconds of 60 Hz client input were delivered");
            Check.Eq(100, player.AntiCheat.TrustScore,
                "ordered burst delivery and packet jitter do not reduce anti-cheat trust");
            return player.Position.Z - start.Z;
        }
        finally
        {
            PlayerInputs.Remove(player.Id);
        }
    }

    private static float SimulateRoomAtRate(int tickRate)
    {
        using Arena arena = new(GameMode.Tdm, Builder.Flat());
        Player player = arena.P;
        PlayerInputQueue queue = PlayerInputs.GetOrCreate(player.Id);
        queue.Reset();

        try
        {
            Vector3 start = player.Position;
            float frameAccumulator = 0f;
            uint sequence = 0;

            // Model a 60 Hz client feeding the real Room.Tick integration.
            // At 30 Hz, two input frames arrive per server tick; at 50 Hz,
            // the 1/2-frame pattern is distributed over each five-tick window.
            for (int tick = 0; tick < tickRate * 2; tick++)
            {
                queue.BeginTick();
                frameAccumulator += 60f / tickRate;
                int frames = (int)MathF.Floor(frameAccumulator + 1e-4f);
                frameAccumulator -= frames;

                for (int i = 0; i < frames; i++)
                {
                    InputAccept accepted = queue.Enqueue(++sequence, 1, 0f, 1f, 0f, 0f, 0);
                    Check.Eq(InputAccept.Accepted, accepted, "normal-rate client input is accepted");
                }

                float dt = 1f / tickRate;
                arena.Step(dt, dt);
            }

            Check.Eq(100, player.AntiCheat.TrustScore,
                "normal 60 Hz input at varying server tick rates does not reduce anti-cheat trust");
            return player.Position.Z - start.Z;
        }
        finally
        {
            PlayerInputs.Remove(player.Id);
        }
    }

    // --------------------------------------------------------------- geometry

    internal sealed class Builder
    {
        public static MapData Flat()
        {
            List<Tri> tris = new()
            {
                Trio(new Vector3(-30f, 0f, -30f), new Vector3(-30f, 0f, 30f), new Vector3(30f, 0f, 30f)),
                Trio(new Vector3(-30f, 0f, -30f), new Vector3(30f, 0f, 30f), new Vector3(30f, 0f, -30f)),
            };
            return Make(tris);
        }

        public static MapData Stair(float height)
        {
            List<Tri> tris = new()
            {
                Trio(new Vector3(-30f, 0f, -30f), new Vector3(-30f, 0f, 2f), new Vector3(30f, 0f, 2f)),
                Trio(new Vector3(-30f, 0f, -30f), new Vector3(30f, 0f, 2f), new Vector3(30f, 0f, -30f)),
                // Front face of the ledge.
                Trio(new Vector3(-30f, 0f, 2f), new Vector3(-30f, height, 2f), new Vector3(30f, height, 2f)),
                Trio(new Vector3(-30f, 0f, 2f), new Vector3(30f, height, 2f), new Vector3(30f, 0f, 2f)),
                // Top of the ledge.
                Trio(new Vector3(-30f, height, 2f), new Vector3(-30f, height, 30f), new Vector3(30f, height, 30f)),
                Trio(new Vector3(-30f, height, 2f), new Vector3(30f, height, 30f), new Vector3(30f, height, 2f)),
            };
            return Make(tris);
        }

        public static MapData Wall()
        {
            List<Tri> tris = new()
            {
                Trio(new Vector3(-30f, 0f, -30f), new Vector3(-30f, 0f, 30f), new Vector3(30f, 0f, 30f)),
                Trio(new Vector3(-30f, 0f, -30f), new Vector3(30f, 0f, 30f), new Vector3(30f, 0f, -30f)),
                Trio(new Vector3(-30f, 0f, 5f), new Vector3(-30f, 4f, 5f), new Vector3(30f, 4f, 5f)),
                Trio(new Vector3(-30f, 0f, 5f), new Vector3(30f, 4f, 5f), new Vector3(30f, 0f, 5f)),
            };
            return Make(tris);
        }

        private static MapData Make(List<Tri> tris)
        {
            MapData map = new()
            {
                Name = "flat",
                Category = "tests",
                Key = "tests/flat",
                Min = new Vector3(-40f, -5f, -40f),
                Max = new Vector3(40f, 40f, 40f),
            };
            // Two spawns on the floor so a room can place bodies without a
            // real map: blue at -2, red at +2 on the Z axis.
            map.Spawns = new[]
            {
                new SpawnPoint { Position = new Vector3(-2f, 0.1f, 0f), Euler = new Vector3(0f, 90f, 0f), Team = 1 },
                new SpawnPoint { Position = new Vector3(2f, 0.1f, 0f), Euler = new Vector3(0f, 270f, 0f), Team = 2 },
            };
            map.BlueIndex = 0;
            map.RedIndex = 1;
            map.RandomIndices = new[] { 0, 1 };
            map.ValidSpawns = new[] { 0, 1 };
            map.Solid = tris.ToArray();
            map.NavSolid = map.Solid;
            map.Bvh = new Bvh(map.Solid, Array.Empty<Shape>());
            return map;
        }

        /// <summary>Triangle with its geometric normal, wound so it points up.</summary>
        private static Tri Trio(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.Y < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }
            normal = Vector3.Normalize(normal);
            return new Tri
            {
                A = a,
                B = b,
                C = c,
                Normal = normal,
                Min = Vector3.Min(a, Vector3.Min(b, c)),
                Max = Vector3.Max(a, Vector3.Max(b, c)),
            };
        }
    }
}
