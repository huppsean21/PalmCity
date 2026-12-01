using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// One driving command for one physics step: what any driver (the player, a police officer, a test,
    /// later a networked client) asks the car to do. The car's physics is the only thing that turns it
    /// into motion, so every driver goes through the same handling, collisions and damage.
    /// Ranges: throttle 0..1, brake 0..1 (brake held when stopped means reverse), steer -1..1.
    /// </summary>
    public struct VehicleCommand
    {
        public float throttle, brake, steer;
        public bool handbrake;
        /// <summary>Counts up with every new command (for the networking stage: sequenced, expiring input).</summary>
        public int sequence;

        /// <summary>The car's old signed form: x = steer, y = throttle minus brake.</summary>
        public Vector2 Move => new Vector2(steer, throttle - brake);

        public static VehicleCommand FromMove(Vector2 move, bool handbrake, int sequence = 0)
        {
            return new VehicleCommand
            {
                steer = Mathf.Clamp(move.x, -1f, 1f),
                throttle = Mathf.Clamp01(move.y),
                brake = Mathf.Clamp01(-move.y),
                handbrake = handbrake,
                sequence = sequence,
            };
        }

        /// <summary>Clamps every field into range, so no driver can ask for more than full lock or full throttle.</summary>
        public VehicleCommand Clamped()
        {
            VehicleCommand c = this;
            c.throttle = float.IsNaN(throttle) ? 0f : Mathf.Clamp01(throttle);
            c.brake = float.IsNaN(brake) ? 0f : Mathf.Clamp01(brake);
            c.steer = float.IsNaN(steer) ? 0f : Mathf.Clamp(steer, -1f, 1f);
            return c;
        }
    }

    /// <summary>Anything that can drive a car: the player's controls or an AI driver (Stage A networking: the server's copy of a client's input).</summary>
    public interface IVehicleInput
    {
        VehicleCommand Read(Car car);
        /// <summary>The horn (the player only, for now).</summary>
        bool Horn { get; }
    }

    /// <summary>The local player's controls (keyboard, mouse or gamepad through GameInput).</summary>
    public sealed class PlayerVehicleInput : IVehicleInput
    {
        public static readonly PlayerVehicleInput Local = new PlayerVehicleInput();
        int m_sequence;
        public VehicleCommand Read(Car car) => VehicleCommand.FromMove(GameInput.Move, GameInput.Handbrake, ++m_sequence);
        public bool Horn => GameInput.Horn;
    }

    /// <summary>A computer driver's controls: police cars (and tests) set them each physics step.</summary>
    public sealed class AiVehicleInput : IVehicleInput
    {
        VehicleCommand m_command;
        int m_sequence;
        public VehicleCommand Command => m_command;
        public void Set(float steer, float throttle, float brake, bool handbrake)
        {
            m_command = new VehicleCommand { steer = steer, throttle = throttle, brake = brake, handbrake = handbrake, sequence = ++m_sequence }.Clamped();
        }
        /// <summary>The old signed form (x steer, y throttle minus brake).</summary>
        public void SetMove(Vector2 move, bool handbrake) => Set(move.x, Mathf.Max(0f, move.y), Mathf.Max(0f, -move.y), handbrake);
        public void Stop() => Set(0f, 0f, 0f, true);
        public VehicleCommand Read(Car car) => m_command;
        public bool Horn => false;
    }
}
