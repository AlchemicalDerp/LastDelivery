using System.Collections;
using LastDelivery.CameraRig;
using LastDelivery.Player;
using LastDelivery.Rendering;
using LastDelivery.Weather;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastDelivery.Tests
{
    /// <summary>Loads the Milestone 1 test scene and checks the systems in it run together.</summary>
    public class FoundationSceneTests
    {
        const string SceneName = "Foundation_Weather";

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SceneRunsWithoutErrors()
        {
            for (int i = 0; i < 30; i++)
                yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator FogVolumeIsActive()
        {
            yield return null;
            var fog = VolumeManager.instance.stack.GetComponent<VolumetricFogVolume>();
            Assert.That(fog, Is.Not.Null);
            Assert.That(fog.IsActive(), Is.True, "The night-rain profile should switch the fog on.");
        }

        [UnityTest]
        public IEnumerator RainFalls()
        {
            yield return new WaitForSeconds(0.5f);
            var rain = Object.FindAnyObjectByType<RainController>();
            Assert.That(rain, Is.Not.Null);
            foreach (var system in rain.GetComponentsInChildren<ParticleSystem>())
                Assert.That(system.particleCount, Is.GreaterThan(0), $"{system.name} has no particles.");
        }

        [UnityTest]
        public IEnumerator WalkerMovesForward()
        {
            var walker = Object.FindAnyObjectByType<EnzoController>();
            Vector3 start = walker.transform.position;
            walker.Scripted = new EnzoController.ScriptedInput { move = Vector2.up };
            yield return new WaitForSeconds(1f);
            walker.Scripted = null;
            Vector3 delta = walker.transform.position - start;
            float moved = new Vector2(delta.x, delta.z).magnitude;
            Assert.That(moved, Is.GreaterThan(1.5f), "One second of full forward input should cover well over a metre.");
        }

        [UnityTest]
        public IEnumerator TeleportPlacesTheWalker()
        {
            var walker = Object.FindAnyObjectByType<EnzoController>();
            var target = new Vector3(1.5f, 0.05f, -20f);
            walker.Teleport(target, 90f);
            yield return null;
            Vector3 delta = walker.transform.position - target;
            Assert.That(new Vector2(delta.x, delta.z).magnitude, Is.LessThan(0.05f));
            Assert.That(walker.Look.Yaw, Is.EqualTo(90f).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator AimingSwitchesToTheAimCamera()
        {
            var walker = Object.FindAnyObjectByType<EnzoController>();
            var rig = Object.FindAnyObjectByType<ThirdPersonCameraRig>();
            Assert.That(rig.AimViewActive, Is.False);

            // Aiming draws the holstered .38 first, then the aim view takes over.
            walker.Scripted = new EnzoController.ScriptedInput { aim = true };
            for (int i = 0; i < 3; i++)
                yield return null;
            Assert.That(rig.AimViewActive, Is.True);

            walker.Scripted = new EnzoController.ScriptedInput { aim = false };
            yield return null;
            yield return null;
            Assert.That(rig.AimViewActive, Is.False);
            walker.Scripted = null;
        }

        [UnityTest]
        public IEnumerator NoirGradeIsOffByDefault()
        {
            yield return null;
            var noir = Object.FindAnyObjectByType<NoirGradeToggle>();
            Assert.That(noir, Is.Not.Null);
            Assert.That(noir.Enabled, Is.False);
        }
    }
}
