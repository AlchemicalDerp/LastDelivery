using LastDelivery.Player;
using NUnit.Framework;
using UnityEngine;

namespace LastDelivery.Tests
{
    public class LocomotionTests
    {
        static readonly LocomotionSettings Settings = LocomotionSettings.Default;

        [Test]
        public void ForwardInputMovesAwayFromCamera()
        {
            var velocity = Locomotion.DesiredVelocity(Vector2.up, cameraYaw: 90f, sprint: false, aiming: false, Settings);
            Assert.That(velocity.x, Is.EqualTo(Settings.runSpeed).Within(1e-4f), "Camera facing +X: forward is +X.");
            Assert.That(velocity.z, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void DiagonalIsNotFaster()
        {
            var diagonal = Locomotion.DesiredVelocity(new Vector2(1f, 1f), 0f, false, false, Settings);
            Assert.That(diagonal.magnitude, Is.EqualTo(Settings.runSpeed).Within(1e-4f));
        }

        [Test]
        public void SprintAndAimSetTopSpeed()
        {
            Assert.That(Locomotion.DesiredVelocity(Vector2.up, 0f, true, false, Settings).magnitude,
                Is.EqualTo(Settings.sprintSpeed).Within(1e-4f));
            Assert.That(Locomotion.DesiredVelocity(Vector2.up, 0f, true, true, Settings).magnitude,
                Is.EqualTo(Settings.aimSpeed).Within(1e-4f), "Aiming wins over sprint.");
        }

        [Test]
        public void NoInputMeansNoVelocity()
        {
            Assert.That(Locomotion.DesiredVelocity(Vector2.zero, 45f, true, false, Settings), Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void AccelerationIsRateLimited()
        {
            var next = Locomotion.Accelerate(Vector3.zero, new Vector3(0f, 0f, 10f), 0.1f, Settings);
            Assert.That(next.z, Is.EqualTo(Settings.acceleration * 0.1f).Within(1e-4f));
        }

        [Test]
        public void StoppingUsesDeceleration()
        {
            var next = Locomotion.Accelerate(new Vector3(0f, 0f, 3f), Vector3.zero, 0.1f, Settings);
            Assert.That(next.z, Is.EqualTo(3f - Settings.deceleration * 0.1f).Within(1e-4f));
        }

        [Test]
        public void AimingFacesCameraEvenWhenStill()
        {
            float yaw = Locomotion.FacingYaw(0f, Vector3.zero, aiming: true, cameraYaw: 30f, deltaTime: 1f, Settings);
            Assert.That(yaw, Is.EqualTo(30f).Within(1e-3f));
        }

        [Test]
        public void StandingStillKeepsFacing()
        {
            float yaw = Locomotion.FacingYaw(42f, Vector3.zero, aiming: false, cameraYaw: 180f, deltaTime: 1f, Settings);
            Assert.That(yaw, Is.EqualTo(42f));
        }
    }
}
