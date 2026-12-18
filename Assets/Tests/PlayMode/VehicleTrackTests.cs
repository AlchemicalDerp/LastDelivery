using System.Collections;
using System.Linq;
using LastDelivery.Characters;
using LastDelivery.Combat;
using LastDelivery.Game;
using LastDelivery.Player;
using LastDelivery.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using L = LastDelivery.Game.VehicleTrackLayout;

namespace LastDelivery.Tests
{
    /// <summary>
    /// Drives the escape car on the test track: the milestone is done when lean, brake fade and
    /// wet-grip loss show up here in numbers. Also getting in and out, cobbles, shooting the car to a
    /// stop, crashing it and the garage. Runs the physics faster than real time.
    /// </summary>
    public class VehicleTrackTests
    {
        const float TimeScale = 4f;
        const float Mph = VehicleController.MetersPerSecondToMph;

        VehicleController car;
        VehicleController target;
        PlayerDriver driver;
        float measured;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync(L.SceneName, LoadSceneMode.Single);
            yield return null;
            car = GameObject.Find(L.PlayerCarName).GetComponent<VehicleController>();
            target = GameObject.Find(L.TargetCarName).GetComponent<VehicleController>();
            driver = Object.FindAnyObjectByType<PlayerDriver>();
            Time.timeScale = TimeScale;
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            Time.timeScale = 1f;
            if (car != null)
                car.Scripted = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheTrackIsInDaylight()
        {
            yield return null;
            var sun = RenderSettings.sun;
            Assert.That(sun != null && sun.type == LightType.Directional && sun.enabled, Is.True, "A sun lights the track.");
            Assert.That(sun.intensity, Is.GreaterThanOrEqualTo(1f), "Full daylight, not moonlight.");
            Assert.That(RenderSettings.skybox, Is.Not.Null, "There's a sky.");
            Assert.That(Camera.main.clearFlags, Is.EqualTo(CameraClearFlags.Skybox), "The camera shows it.");
            var floods = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(l => l.name == "Sodium Flood").ToArray();
            Assert.That(floods, Is.Not.Empty);
            Assert.That(floods.All(l => !l.enabled), Is.True, "Floodlights are off by day.");
        }

        static IEnumerator Seconds(float seconds)
        {
            int steps = Mathf.CeilToInt(seconds / Time.fixedDeltaTime);
            for (int i = 0; i < steps; i++)
                yield return new WaitForFixedUpdate();
        }

        /// <summary>Takes the wheel without Enzo, for physics tests.</summary>
        void Drive(VehicleController vehicle)
        {
            if (!vehicle.HasDriver)
                Assert.That(vehicle.TakeWheel("test driver"), Is.True);
            vehicle.SteeringAssist = true;
        }

        /// <summary>Steers to hold a lane heading north.</summary>
        static float KeepLane(VehicleController v, float laneX)
        {
            float offset = v.transform.position.x - laneX;
            float yaw = Mathf.DeltaAngle(0f, v.transform.eulerAngles.y);
            return Mathf.Clamp(-offset * 0.25f - yaw * 0.06f, -1f, 1f);
        }

        /// <summary>Brings the car up to a speed heading north on a lane, then stops it hard. Sets <see cref="measured"/>.</summary>
        IEnumerator BrakeTest(float laneX, float mph, float drumTemperature = -1f)
        {
            Drive(car);
            car.Teleport(new Vector3(laneX, 0.02f, -60f), 0f, mph / Mph);
            // Hold the speed briefly so the springs settle at speed.
            for (int i = 0; i < 150; i++)
            {
                float error = mph / Mph - car.ForwardSpeed;
                car.Scripted = new VehicleInput { forward = Mathf.Clamp01(error * 0.5f + 0.3f), steer = KeepLane(car, laneX) };
                yield return new WaitForFixedUpdate();
            }
            if (drumTemperature > 0f)
                car.SetBrakeTemperature(drumTemperature);
            Vector3 start = car.transform.position;
            int guard = 0;
            while (car.ForwardSpeed > 0.3f && guard++ < 3000)
            {
                car.Scripted = new VehicleInput { back = 1f, steer = KeepLane(car, laneX) };
                yield return new WaitForFixedUpdate();
            }
            car.Scripted = new VehicleInput();
            Vector3 travelled = car.transform.position - start;
            travelled.y = 0f;
            measured = travelled.magnitude;
        }

        /// <summary>Average body roll over a stretch of driving. Sets <see cref="measured"/>.</summary>
        IEnumerator MeanRoll(float seconds)
        {
            float sum = 0f;
            int n = 0;
            int steps = Mathf.CeilToInt(seconds / Time.fixedDeltaTime);
            for (int i = 0; i < steps; i++)
            {
                yield return new WaitForFixedUpdate();
                sum += car.BodyRoll;
                n++;
            }
            measured = sum / Mathf.Max(1, n);
        }

        // ------------------------------------------------------------------ Basics

        [UnityTest]
        public IEnumerator SceneRunsWithoutErrors()
        {
            for (int i = 0; i < 60; i++)
                yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator EachCarHasOneControllerWithFourWheels()
        {
            yield return null;
            var controllers = Object.FindObjectsByType<VehicleController>();
            Assert.That(controllers.Length, Is.EqualTo(2), "The escape car and the target car.");
            foreach (var c in controllers)
            {
                Assert.That(c.GetComponents<VehicleController>().Length, Is.EqualTo(1), $"{c.name}: one controller.");
                Assert.That(c.WheelCount, Is.EqualTo(4), c.name);
                Assert.That(c.Definition, Is.Not.Null, $"{c.name}: configured by the kit.");
            }
        }

        [UnityTest]
        public IEnumerator TheKeysAreLive()
        {
            yield return null;
            var enabled = InputSystem.ListEnabledActions();
            Assert.That(enabled.Exists(a => a.actionMap.name == "OnFoot" && a.name == "Move"), Is.True, "WASD walks.");
            Assert.That(enabled.Exists(a => a.actionMap.name == "OnFoot" && a.name == "EnterVehicle"), Is.True, "F gets in.");
            Assert.That(enabled.Exists(a => a.actionMap.name == "Debug" && a.name == "ToggleTelemetry"), Is.True, "Debug keys.");
            Assert.That(driver.TryEnter(car), Is.True);
            yield return null;
            enabled = InputSystem.ListEnabledActions();
            Assert.That(enabled.Exists(a => a.actionMap.name == "Vehicle" && a.name == "Throttle"), Is.True, "W drives.");
        }

        [UnityTest]
        public IEnumerator TheCarSettlesOnItsSprings()
        {
            yield return Seconds(3f);
            for (int i = 0; i < car.WheelCount; i++)
            {
                var w = car.GetWheel(i);
                Assert.That(w.grounded, Is.True, $"Wheel {i} on the ground.");
                Assert.That(w.compression, Is.InRange(0.08f, 0.3f), $"Wheel {i} sag.");
            }
            Assert.That(car.Body.linearVelocity.magnitude, Is.LessThan(0.05f));
            Assert.That(Mathf.Abs(car.BodyRoll), Is.LessThan(1f));
            Assert.That(car.transform.position.y, Is.InRange(-0.1f, 0.1f), "The origin sits on the ground.");
        }

        [UnityTest]
        public IEnumerator EnzoGetsInAndOut()
        {
            Time.timeScale = 1f;
            yield return null;
            yield return null;
            Assert.That(driver.Nearby, Is.SameAs(car), "Standing at the driver's door.");
            Assert.That(driver.Prompt, Is.EqualTo("Get in"));

            Assert.That(driver.TryEnter(car), Is.True);
            yield return null;
            Assert.That(driver.IsDriving, Is.True);
            Assert.That(car.HasDriver, Is.True);
            Assert.That(car.EngineRunning, Is.True);
            Assert.That(driver.GetComponent<EnzoController>().enabled, Is.False);
            Assert.That(driver.GetComponentInChildren<Renderer>().enabled, Is.False, "Enzo is inside, not standing in the road.");

            driver.RequestExit();
            for (int i = 0; i < 5; i++)
                yield return null;
            Assert.That(driver.IsDriving, Is.False);
            Assert.That(car.HasDriver, Is.False);
            Assert.That(driver.GetComponent<EnzoController>().enabled, Is.True);
            Vector3 offset = driver.transform.position - car.DriverDoor.position;
            offset.y = 0f;
            Assert.That(offset.magnitude, Is.LessThan(0.5f), "Out by the driver's door.");
            var body = driver.GetComponentInChildren<HumanoidBody>();
            Assert.That(body, Is.Not.Null);
            Assert.That(body.Parts.All(c => !c.enabled), Is.True, "Getting out doesn't switch Enzo's ragdoll on.");
            Assert.That(driver.GetComponentsInChildren<Renderer>().All(r => r.enabled), Is.True, "He's visible again.");
        }

        [UnityTest]
        public IEnumerator GettingOutAtSpeedBrakesFirst()
        {
            Time.timeScale = 1f;
            yield return null;
            Assert.That(driver.TryEnter(car), Is.True);
            car.Teleport(new Vector3(L.DryLaneX, 0.02f, -100f), 0f, 12f);
            driver.RequestExit();
            yield return Seconds(0.3f);
            Assert.That(driver.IsDriving, Is.True, "Still at the wheel while moving.");
            Assert.That(car.Brake, Is.GreaterThan(0.5f));
            Time.timeScale = TimeScale;
            int guard = 0;
            while (driver.IsDriving && guard++ < 1000)
                yield return new WaitForFixedUpdate();
            Assert.That(driver.IsDriving, Is.False);
            Assert.That(car.SpeedMph, Is.LessThan(5f));
        }

        // ------------------------------------------------------------------ The milestone: spec, lean, fade, wet grip

        [UnityTest]
        public IEnumerator ZeroToSixtyIsSlowLikeTheSpecSays()
        {
            Drive(car);
            car.Teleport(new Vector3(L.DryLaneX, 0.02f, -L.LaneHalfLength + 3f), 0f);
            yield return Seconds(1f);
            float t = 0f;
            while (car.SpeedMph < 60f && t < 30f)
            {
                car.Scripted = new VehicleInput { forward = 1f, steer = KeepLane(car, L.DryLaneX) };
                yield return new WaitForFixedUpdate();
                t += Time.fixedDeltaTime;
            }
            Report($"0-60 mph: {t:0.0} s");
            Assert.That(t, Is.InRange(15f, 22f), $"0–60 mph took {t:0.0} s.");
        }

        /// <summary>Writes a measured figure to the log, for the progress notes.</summary>
        static void Report(string line) => Debug.Log("[Measure] " + line);

        [UnityTest]
        public IEnumerator TheBodyLeansHardInACorner()
        {
            Drive(car);
            var pilot = car.gameObject.AddComponent<VehicleAutopilot>();
            var c = L.DrySkidpad;
            var circle = VehicleAutopilot.Circle(c, L.SkidpadRadius, 32, clockwise: false);
            // Start on the circle heading round it to the left.
            car.Teleport(circle[0], 270f, 12f);
            pilot.SetRoute(circle, new[] { 12f }, true);
            yield return Seconds(5f);
            float lateral = car.LateralG;
            Assert.That(lateral, Is.LessThan(-0.4f), "Turning left: pulled to the left.");
            yield return MeanRoll(2f);
            Report($"Dry skidpad, 25 m radius at 12 m/s: {-lateral:0.00} g, body roll {measured:0.0} deg");
            Assert.That(measured, Is.GreaterThan(3f), $"Leans out of the turn (right side down): {measured:0.0}°.");
            Vector3 fromCentre = car.transform.position - c;
            fromCentre.y = 0f;
            Assert.That(fromCentre.magnitude, Is.InRange(L.SkidpadRadius - 4f, L.SkidpadRadius + 4f), "Still on the circle.");
            Object.Destroy(pilot);
        }

        [UnityTest]
        public IEnumerator TheNoseDivesUnderBraking()
        {
            Drive(car);
            car.Teleport(new Vector3(L.DryLaneX, 0.02f, -60f), 0f, 20f);
            yield return Seconds(1f);
            float maxPitch = 0f;
            for (int i = 0; i < 100; i++)
            {
                car.Scripted = new VehicleInput { back = 1f, steer = KeepLane(car, L.DryLaneX) };
                yield return new WaitForFixedUpdate();
                maxPitch = Mathf.Max(maxPitch, car.BodyPitch);
            }
            Report($"Full brake from 45 mph: nose dive {maxPitch:0.0} deg, {-car.LongitudinalG:0.00} g");
            Assert.That(maxPitch, Is.GreaterThan(1.2f), $"Nose dive {maxPitch:0.0}°.");
            Assert.That(car.LongitudinalG, Is.LessThan(-0.3f));
        }

        [UnityTest]
        public IEnumerator HotDrumsStopFarLonger()
        {
            yield return BrakeTest(L.DryLaneX, 40f);
            float cold = measured;
            yield return BrakeTest(L.DryLaneX, 40f, car.Spec.brakes.fadeEnd - 40f);
            float hot = measured;
            Report($"40-0 mph, dry: cold drums {cold:0.0} m, hot drums ({car.Spec.brakes.fadeEnd - 40f:0} C) {hot:0.0} m");
            Assert.That(cold, Is.InRange(15f, 35f), $"Cold stop from 40 mph: {cold:0.0} m.");
            Assert.That(hot, Is.GreaterThan(cold * 1.3f), $"Hot {hot:0.0} m against cold {cold:0.0} m.");
        }

        [UnityTest]
        public IEnumerator RepeatedStopsHeatTheDrums()
        {
            float first = 0f;
            for (int i = 0; i < 5; i++)
            {
                yield return BrakeTest(L.DryLaneX, 50f);
                if (i == 0)
                    first = measured;
            }
            Report($"Five 50-0 mph stops back to back: first {first:0.0} m, fifth {measured:0.0} m, drums {car.BrakeTemperature:0} C");
            Assert.That(car.BrakeTemperature, Is.GreaterThan(car.Spec.brakes.fadeStart), $"Drums at {car.BrakeTemperature:0} °C.");
            Assert.That(measured, Is.GreaterThan(first * 1.15f), $"Fifth stop {measured:0.0} m, first {first:0.0} m.");
        }

        [UnityTest]
        public IEnumerator TheWetLaneStopsMuchLonger()
        {
            yield return BrakeTest(L.DryLaneX, 40f);
            float dry = measured;
            car.SetBrakeTemperature(20f);
            yield return BrakeTest(L.WetLaneX, 40f);
            float wet = measured;
            Report($"40-0 mph, cold drums: dry {dry:0.0} m, wet {wet:0.0} m ({wet / dry:0.00}x)");
            Assert.That(wet, Is.GreaterThan(dry * 1.3f), $"Wet {wet:0.0} m against dry {dry:0.0} m.");
            Assert.That(car.GetWheel(0).wetness, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator TheWetPadSlidesWhereTheDryPadGrips()
        {
            Drive(car);
            var pilot = car.gameObject.AddComponent<VehicleAutopilot>();
            foreach (var (pad, label) in new[] { (L.DrySkidpad, "dry"), (L.WetSkidpad, "wet") })
            {
                var circle = VehicleAutopilot.Circle(pad, L.SkidpadRadius, 32, clockwise: false);
                car.Teleport(circle[0], 270f, 12.5f);
                pilot.SetRoute(circle, new[] { 12.5f }, true);
                yield return Seconds(6f);
                Vector3 off = car.transform.position - pad;
                off.y = 0f;
                Report($"{label} skidpad at 12.5 m/s: ends {off.magnitude:0.0} m from the centre of a 25 m circle");
                if (label == "dry")
                    Assert.That(off.magnitude, Is.LessThan(L.SkidpadRadius + 4f), "Holds the dry circle.");
                else
                    Assert.That(off.magnitude, Is.GreaterThan(L.SkidpadRadius + 4f), "Washes wide on the wet one.");
            }
            Object.Destroy(pilot);
        }

        [UnityTest]
        public IEnumerator CobblesShakeTheCar()
        {
            Drive(car);
            float asphalt = 0f, cobbles = 0f;
            foreach (var (x, label) in new[] { (L.DryLaneX, "asphalt"), (L.CobbleX, "cobbles") })
            {
                car.Teleport(new Vector3(x, 0.02f, -150f), 0f, 12f);
                yield return Seconds(1f);
                float sum = 0f, sumSq = 0f;
                int n = 0;
                for (int i = 0; i < 300; i++)
                {
                    car.Scripted = new VehicleInput { forward = 0.4f, steer = KeepLane(car, x) };
                    yield return new WaitForFixedUpdate();
                    float c = car.GetWheel(0).compression;
                    sum += c;
                    sumSq += c * c;
                    n++;
                }
                float variance = sumSq / n - (sum / n) * (sum / n);
                if (label == "asphalt")
                    asphalt = variance;
                else
                    cobbles = variance;
            }
            Report($"Suspension travel (std dev, front left): asphalt {Mathf.Sqrt(Mathf.Max(0f, asphalt)) * 1000f:0.0} mm, cobbles {Mathf.Sqrt(Mathf.Max(0f, cobbles)) * 1000f:0.0} mm");
            Assert.That(cobbles, Is.GreaterThan(asphalt * 4f + 1e-6f), "The suspension works over the stones.");
        }

        // ------------------------------------------------------------------ Damage

        static Collider Part(VehicleController v, string name)
        {
            foreach (var c in v.GetComponentsInChildren<Collider>())
                if (c.name == name)
                    return c;
            Assert.Fail($"No collider named {name}.");
            return null;
        }

        static WeaponDefinition TestPistol()
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.damage = 34f;
            w.range = 80f;
            w.falloffStart = 10f;
            w.falloffEnd = 25f;
            w.minDamageScale = 0.55f;
            w.impactForce = 5f;
            return w;
        }

        [UnityTest]
        public IEnumerator AShotTyreGoesFlat()
        {
            yield return Seconds(1f);
            var tyre = Part(target, "Tyre Hit Box FL");
            // The target car faces east; its left side faces north. Shoot from the north at the front-left tyre.
            Vector3 aim = tyre.bounds.center;
            Vector3 origin = aim + Vector3.forward * 6f + Vector3.up * 0.3f;
            var shot = Gunfire.Fire(TestPistol(), origin, aim - origin, null);
            Assert.That(shot.collider, Is.SameAs(tyre), $"Hit {shot.collider?.name}.");
            Assert.That(target.Damage.State.IsFlat(0), Is.True);
            // The hit box rides with the body, so its height is that corner's height.
            float before = tyre.bounds.center.y;
            yield return Seconds(1.5f);
            Report($"Shot tyre: that corner drops {(before - tyre.bounds.center.y) * 100f:0.0} cm");
            Assert.That(tyre.bounds.center.y, Is.LessThan(before - 0.03f), "That corner drops.");
        }

        [UnityTest]
        public IEnumerator AHoledRadiatorSteams()
        {
            yield return null;
            var grille = Part(target, "Hull (grille: radiator)");
            target.Damage.TakeShot(new DamageInfo { amount = 30f, point = grille.bounds.center, direction = -target.transform.forward }, grille);
            Assert.That(target.Damage.State.IsLeaking, Is.True);
            Assert.That(target.Damage.HoleCount, Is.EqualTo(1));
            yield return Seconds(0.5f);
            var steam = target.transform.Find("Radiator Steam").GetComponent<ParticleSystem>();
            Assert.That(steam.emission.rateOverTime.constant, Is.GreaterThan(0f));
        }

        [UnityTest]
        public IEnumerator ShotToAStopNotToAnExplosion()
        {
            Drive(car);
            car.Teleport(new Vector3(L.DryLaneX, 0.02f, -170f), 0f, 10f);
            var hood = Part(car, "Hull (hood: engine)");
            int shots = 0;
            while (car.EngineRunning && shots < 40)
            {
                car.Scripted = new VehicleInput { forward = 1f, steer = KeepLane(car, L.DryLaneX) };
                car.Damage.TakeShot(new DamageInfo { amount = 34f * 0.55f, point = hood.bounds.center, direction = Vector3.down }, hood);
                shots++;
                yield return Seconds(0.25f);
            }
            Assert.That(car.EngineRunning, Is.False, "The engine died.");
            Assert.That(shots, Is.InRange(5, 20));
            // No power: it coasts to a stop on its own.
            float coasted = 0f;
            while (car.SpeedMph > 2f && coasted < 90f)
            {
                car.Scripted = new VehicleInput { forward = 1f, steer = KeepLane(car, L.DryLaneX) };
                yield return new WaitForFixedUpdate();
                coasted += Time.fixedDeltaTime;
            }
            Assert.That(car.SpeedMph, Is.LessThan(3f), "Coasted to a stop.");
            Assert.That(car.gameObject.activeInHierarchy, Is.True, "No explosion.");
        }

        [UnityTest]
        public IEnumerator HittingTheWallDentsTheCarAndBreaksGlass()
        {
            Drive(car);
            var wall = L.CrashWall;
            car.Teleport(new Vector3(wall.x, 0.02f, wall.z - 25f), 0f, 13f);
            for (int i = 0; i < 400; i++)
            {
                car.Scripted = new VehicleInput { forward = 0.6f, steer = KeepLane(car, wall.x) };
                yield return new WaitForFixedUpdate();
            }
            var damage = car.Damage;
            Report($"Wall at about 30 mph: {damage.DentCount} dents, {damage.BrokenWindows} windows broken, radiator {damage.State.RadiatorFraction:P0}, engine running {car.EngineRunning}");
            Assert.That(damage.DentCount, Is.GreaterThan(0), "Dented.");
            Assert.That(damage.BrokenWindows, Is.GreaterThan(0), "Glass broke.");
            Assert.That(damage.State.RadiatorFraction, Is.LessThan(1f), "The nose took it: radiator damaged.");

            damage.Repair();
            Assert.That(damage.DentCount, Is.EqualTo(0));
            Assert.That(damage.BrokenWindows, Is.EqualTo(0));
            Assert.That(damage.State.RadiatorFraction, Is.EqualTo(1f));
        }

        // ------------------------------------------------------------------ Tuning

        [UnityTest]
        public IEnumerator HeavyDutySuspensionLeansLess()
        {
            var garage = Object.FindAnyObjectByType<GarageBay>();
            TuningPart springs = null;
            foreach (var p in garage.Parts)
                if (p != null && p.id == "heavy_springs")
                    springs = p;
            Assert.That(springs, Is.Not.Null);

            Drive(car);
            var pilot = car.gameObject.AddComponent<VehicleAutopilot>();
            var circle = VehicleAutopilot.Circle(L.DrySkidpad, L.SkidpadRadius, 32, clockwise: false);
            car.Teleport(circle[0], 270f, 12f);
            pilot.SetRoute(circle, new[] { 12f }, true);
            yield return Seconds(5f);
            yield return MeanRoll(2f);
            float stock = measured;

            Assert.That(car.Tune.Install(springs), Is.True);
            Assert.That(car.Spec.suspension.springRate, Is.GreaterThan(car.Definition.suspension.springRate));
            car.Teleport(circle[0], 270f, 12f);
            pilot.SetRoute(circle, new[] { 12f }, true);
            yield return Seconds(5f);
            yield return MeanRoll(2f);
            float tuned = measured;
            Report($"Skidpad roll: stock {stock:0.0} deg, heavy-duty springs {tuned:0.0} deg");
            Assert.That(tuned, Is.LessThan(stock * 0.85f), $"Tuned {tuned:0.0}° against stock {stock:0.0}°.");
            car.Tune.Remove(springs);
            Object.Destroy(pilot);
        }
    }
}
