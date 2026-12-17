using LastDelivery.CameraRig;
using NUnit.Framework;
using UnityEngine;

namespace LastDelivery.Tests
{
    public class LookAnglesTests
    {
        static readonly LookSettings Settings = new LookSettings
        {
            mouseDegreesPerPixel = 0.1f,
            stickYawSpeed = 200f,
            stickPitchSpeed = 100f,
            minPitch = -60f,
            maxPitch = 70f,
        };

        [Test]
        public void MouseMovesRightTurnsRight()
        {
            var look = new LookAngles(0f, 0f).Apply(new Vector2(100f, 0f), Vector2.zero, 0.016f, Settings);
            Assert.That(look.Yaw, Is.EqualTo(10f).Within(1e-4f));
        }

        [Test]
        public void MouseUpLooksUp()
        {
            var look = new LookAngles(0f, 0f).Apply(new Vector2(0f, 50f), Vector2.zero, 0.016f, Settings);
            Assert.That(look.Pitch, Is.EqualTo(-5f).Within(1e-4f), "Negative pitch is looking up in Unity.");
        }

        [Test]
        public void InvertYFlipsPitch()
        {
            var inverted = Settings;
            inverted.invertY = true;
            var look = new LookAngles(0f, 0f).Apply(new Vector2(0f, 50f), Vector2.zero, 0.016f, inverted);
            Assert.That(look.Pitch, Is.EqualTo(5f).Within(1e-4f));
        }

        [Test]
        public void StickTurnIsPerSecondAndMouseIsNot()
        {
            var halfSecond = new LookAngles(0f, 0f).Apply(Vector2.zero, new Vector2(1f, 0f), 0.5f, Settings);
            Assert.That(halfSecond.Yaw, Is.EqualTo(100f).Within(1e-3f));

            var mouseSlowFrame = new LookAngles(0f, 0f).Apply(new Vector2(10f, 0f), Vector2.zero, 0.5f, Settings);
            var mouseFastFrame = new LookAngles(0f, 0f).Apply(new Vector2(10f, 0f), Vector2.zero, 0.01f, Settings);
            Assert.That(mouseSlowFrame.Yaw, Is.EqualTo(mouseFastFrame.Yaw), "Mouse delta must not scale with frame time.");
        }

        [Test]
        public void PitchIsClamped()
        {
            var down = new LookAngles(0f, 0f).Apply(new Vector2(0f, -10000f), Vector2.zero, 0.016f, Settings);
            var up = new LookAngles(0f, 0f).Apply(new Vector2(0f, 10000f), Vector2.zero, 0.016f, Settings);
            Assert.That(down.Pitch, Is.EqualTo(Settings.maxPitch));
            Assert.That(up.Pitch, Is.EqualTo(Settings.minPitch));
        }

        [TestCase(370f, 10f)]
        [TestCase(-10f, 350f)]
        [TestCase(720f, 0f)]
        public void YawWrapsIntoZeroTo360(float input, float expected)
        {
            Assert.That(LookAngles.WrapYaw(input), Is.EqualTo(expected).Within(1e-3f));
        }

        [Test]
        public void AimSensitivityScaleSlowsTurning()
        {
            var full = new LookAngles(0f, 0f).Apply(new Vector2(100f, 0f), Vector2.zero, 0.016f, Settings);
            var aiming = new LookAngles(0f, 0f).Apply(new Vector2(100f, 0f), Vector2.zero, 0.016f, Settings, 0.5f);
            Assert.That(aiming.Yaw, Is.EqualTo(full.Yaw * 0.5f).Within(1e-4f));
        }
    }
}
