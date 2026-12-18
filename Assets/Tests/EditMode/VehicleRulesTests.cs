using System.Collections.Generic;
using LastDelivery.Game;
using LastDelivery.Vehicles;
using NUnit.Framework;
using UnityEngine;

namespace LastDelivery.Tests
{
    /// <summary>
    /// The car's rules without physics: the spec ranges from the design document (weight, power,
    /// 0–60, top speed), drum brakes that fade and recover, tyres that lose grip in the wet, slow
    /// steering, gear changes, tuning, damage and the stop log.
    /// </summary>
    public class VehicleRulesTests
    {
        const float G = 9.81f;
        const float Mph = VehicleController.MetersPerSecondToMph;
        static VehicleSpec Spec => VehicleSpec.Default;

        /// <summary>
        /// Straight-line run with the real gearbox, drag, rolling resistance and a rear-wheel
        /// traction limit. Returns seconds to reach the speed (or the time limit).
        /// </summary>
        static float Accelerate(VehicleSpec spec, float targetMph, float limit, out float finalMph)
        {
            var gearbox = new Gearbox();
            gearbox.Reset(1);
            float v = 0f, t = 0f, dt = 0.01f;
            float m = spec.body.mass;
            float rearShare = 0.5f - spec.body.centerOfMassForward / spec.body.wheelbase;
            while (t < limit && v * Mph < targetMph)
            {
                gearbox.Step(spec, dt, v, 1f, true, 1f);
                float traction = TireModel.Friction(spec.tires, SurfaceKind.Asphalt, 0f) * m * G * rearShare;
                float drive = Mathf.Min(gearbox.DriveForce, traction);
                float drag = 0.5f * 1.225f * spec.body.dragArea * v * v + spec.body.rollingResistance * m * G;
                v = Mathf.Max(0f, v + (drive - drag) / m * dt);
                t += dt;
            }
            finalMph = v * Mph;
            return t;
        }

        /// <summary>One full stop from a speed, heating the drums. Returns the distance.</summary>
        static float Stop(VehicleSpec spec, DrumBrakes brakes, float fromMph, float wetness)
        {
            float v = fromMph / Mph, distance = 0f, dt = 0.01f;
            float m = spec.body.mass;
            float grip = TireModel.Friction(spec.tires, SurfaceKind.Asphalt, wetness) * m * G;
            while (v > 0.05f)
            {
                float brake = brakes.Force(spec.brakes, 1f);
                // Locked wheels slide at the sliding friction.
                float force = brake > grip ? grip * spec.tires.slideFriction : brake;
                float drag = 0.5f * 1.225f * spec.body.dragArea * v * v + spec.body.rollingResistance * m * G;
                brakes.Heat(spec.brakes, Mathf.Min(brake, force) * v * dt);
                brakes.Cool(spec.brakes, v, dt);
                v = Mathf.Max(0f, v - (force + drag) / m * dt);
                distance += v * dt;
            }
            return distance;
        }

        // ------------------------------------------------------------------ Spec ranges

        [Test]
        public void WeighsLikeAPostwarSedan() => Assert.That(Spec.body.mass, Is.InRange(1400f, 2000f));

        [Test]
        public void MakesBetween85And150Horsepower()
        {
            float hp = EngineModel.PeakPowerHp(Spec.engine, out float rpm);
            Assert.That(hp, Is.InRange(85f, 150f));
            Assert.That(rpm, Is.LessThan(Spec.engine.redlineRpm));
        }

        [Test]
        public void ZeroToSixtyTakes15To22Seconds()
        {
            float t = Accelerate(Spec, 60f, 60f, out _);
            Assert.That(t, Is.InRange(15f, 22f));
        }

        [Test]
        public void TopSpeedIs75To95Mph()
        {
            Accelerate(Spec, 200f, 150f, out float top);
            Assert.That(top, Is.InRange(75f, 95f));
        }

        [Test]
        public void TheEngineGovernsAtTheRedline()
        {
            Assert.That(EngineModel.TorqueAt(Spec.engine, Spec.engine.redlineRpm + 500f), Is.EqualTo(0f));
            Assert.That(EngineModel.TorqueAt(Spec.engine, 1800f), Is.GreaterThan(EngineModel.TorqueAt(Spec.engine, 600f)));
        }

        // ------------------------------------------------------------------ Brakes

        [Test]
        public void ColdDrumsBrakeFullyAndHotOnesFade()
        {
            var b = Spec.brakes;
            Assert.That(DrumBrakes.Effectiveness(b, b.ambientTemperature), Is.EqualTo(1f));
            Assert.That(DrumBrakes.Effectiveness(b, b.fadeEnd), Is.EqualTo(b.fadeFloor).Within(1e-4f));
            Assert.That(DrumBrakes.Effectiveness(b, (b.fadeStart + b.fadeEnd) * 0.5f), Is.InRange(b.fadeFloor + 0.01f, 0.99f));
            Assert.That(DrumBrakes.Describe(b, b.ambientTemperature), Is.EqualTo("Cool"));
            Assert.That(DrumBrakes.Describe(b, b.fadeEnd), Is.EqualTo("Badly faded"));
        }

        [Test]
        public void RepeatedHardStopsGetLonger()
        {
            var spec = Spec;
            var brakes = new DrumBrakes(spec.brakes.ambientTemperature);
            var distances = new List<float>();
            for (int i = 0; i < 6; i++)
            {
                distances.Add(Stop(spec, brakes, 50f, 0f));
                // A few seconds back up to speed between stops: not enough to cool.
                for (int k = 0; k < 800; k++)
                    brakes.Cool(spec.brakes, 15f, 0.01f);
            }
            Assert.That(distances[0], Is.InRange(30f, 50f), "First stop from 50 mph.");
            Assert.That(distances[5], Is.GreaterThan(distances[0] * 1.2f), "Six stops in, the drums have faded.");
            Assert.That(brakes.Temperature, Is.GreaterThan(spec.brakes.fadeStart));
        }

        [Test]
        public void DrumsCoolOffWithAirflow()
        {
            var b = Spec.brakes;
            var brakes = new DrumBrakes(b.ambientTemperature) { Temperature = b.fadeEnd };
            for (int i = 0; i < 9000; i++)
                brakes.Cool(b, 15f, 0.01f);
            Assert.That(brakes.Temperature, Is.LessThan(b.fadeStart), "90 s of driving cools them.");
            var parked = new DrumBrakes(b.ambientTemperature) { Temperature = b.fadeEnd };
            for (int i = 0; i < 9000; i++)
                parked.Cool(b, 0f, 0.01f);
            Assert.That(parked.Temperature, Is.GreaterThan(brakes.Temperature), "Standing still cools them slower.");
        }

        [Test]
        public void AWetStopIsMuchLonger()
        {
            var spec = Spec;
            float dry = Stop(spec, new DrumBrakes(20f), 40f, 0f);
            float wet = Stop(spec, new DrumBrakes(20f), 40f, 1f);
            Assert.That(wet, Is.GreaterThan(dry * 1.35f));
        }

        // ------------------------------------------------------------------ Tyres

        [Test]
        public void WetRoadsGripLessAndWetStoneLeast()
        {
            var t = Spec.tires;
            float dry = TireModel.Friction(t, SurfaceKind.Asphalt, 0f);
            float wet = TireModel.Friction(t, SurfaceKind.Asphalt, 1f);
            float wetBlock = TireModel.Friction(t, SurfaceKind.BelgianBlock, 1f);
            float wetCobble = TireModel.Friction(t, SurfaceKind.Cobblestone, 1f);
            Assert.That(dry, Is.InRange(0.6f, 0.95f), "Narrow bias-ply tyres: low grip even dry.");
            Assert.That(wet, Is.LessThan(dry * 0.7f));
            Assert.That(wetBlock, Is.LessThan(wet));
            Assert.That(wetCobble, Is.LessThan(wetBlock));
            Assert.That(TireModel.Friction(t, SurfaceKind.Asphalt, 1f, 1.1f), Is.GreaterThan(wet), "Better tyres help in the wet.");
        }

        [Test]
        public void BrakingAndCorneringShareTheGrip()
        {
            var t = Spec.tires;
            float load = 4000f, mu = 0.8f, grip = mu * load;
            float slip = t.peakSlipAngle * Mathf.Deg2Rad;
            var cornering = TireModel.Solve(t, 0f, false, slip, load, mu);
            var both = TireModel.Solve(t, -grip * 0.8f, true, slip, load, mu);
            Assert.That(Mathf.Abs(cornering.lateral), Is.EqualTo(grip).Within(grip * 0.02f));
            Assert.That(Mathf.Abs(both.lateral), Is.LessThan(grip * 0.65f));
            Assert.That(both.locked, Is.False);

            var locked = TireModel.Solve(t, -grip * 1.5f, true, slip, load, mu);
            Assert.That(locked.locked, Is.True);
            Assert.That(Mathf.Abs(locked.longitudinal), Is.EqualTo(grip * t.slideFriction).Within(1f));
            Assert.That(Mathf.Abs(locked.lateral), Is.LessThanOrEqualTo(grip * TireModel.SideGripWhenSkidding + 0.01f), "Locked wheels don't steer.");

            var spinning = TireModel.Solve(t, grip * 1.5f, false, 0f, load, mu);
            Assert.That(spinning.spinning, Is.True);
        }

        [Test]
        public void CorneringForcePeaksThenFallsAwayGently()
        {
            var t = Spec.tires;
            float peak = t.peakSlipAngle * Mathf.Deg2Rad;
            Assert.That(TireModel.CorneringFraction(t, 0f), Is.EqualTo(0f));
            Assert.That(TireModel.CorneringFraction(t, peak), Is.EqualTo(-1f).Within(0.01f));
            float past = Mathf.Abs(TireModel.CorneringFraction(t, peak * 3f));
            Assert.That(past, Is.InRange(0.6f, 0.99f), "Past the peak the tyre slides, it doesn't let go.");
            Assert.That(TireModel.CorneringFraction(t, -peak), Is.EqualTo(1f).Within(0.01f), "Pushes against the slip.");
        }

        // ------------------------------------------------------------------ Steering and suspension

        [Test]
        public void SteeringIsSlowAndTightensWithSpeed()
        {
            var s = Spec.steering;
            Assert.That(SteeringModel.MaxLock(s, 0f), Is.EqualTo(s.maxLock));
            Assert.That(SteeringModel.MaxLock(s, 40f), Is.EqualTo(s.highSpeedLock));
            // From straight to full lock takes a good fraction of a second, even parked.
            float angle = 0f, time = 0f;
            while (angle < s.maxLock - 0.01f && time < 5f)
            {
                angle = SteeringModel.Step(s, angle, 1f, 0f, 0.01f);
                time += 0.01f;
            }
            Assert.That(time, Is.InRange(0.25f, 1.0f));
        }

        [Test]
        public void TheAssistCountersASlideOnlyWhenMoving()
        {
            var s = Spec.steering;
            Assert.That(SteeringModel.CounterSteer(s, 20f, 2f), Is.EqualTo(0f));
            Assert.That(SteeringModel.CounterSteer(s, 2f, 20f), Is.EqualTo(0f));
            Assert.That(SteeringModel.CounterSteer(s, 20f, 20f), Is.GreaterThan(0f), "Rear stepping out right: steer right.");
        }

        [Test]
        public void SoftSpringsCarryTheCarAndDampBothWays()
        {
            var s = Spec.suspension;
            float corner = Spec.body.mass * G * 0.25f;
            float sag = corner / s.springRate;
            Assert.That(sag, Is.InRange(0.1f, s.travel * 0.7f), "Settles in the soft part of the travel.");
            Assert.That(SuspensionModel.Force(s, sag, 0f), Is.EqualTo(corner).Within(corner * 0.01f));
            Assert.That(SuspensionModel.Force(s, sag, 0.5f), Is.GreaterThan(corner), "Bump damping.");
            Assert.That(SuspensionModel.Force(s, sag, -0.5f), Is.LessThan(corner), "Rebound damping.");
            Assert.That(SuspensionModel.Force(s, s.travel + 0.05f, 0f), Is.GreaterThan(s.springRate * (s.travel + 0.05f) * 1.5f), "Bump stop.");
            Assert.That(SuspensionModel.Force(s, 0f, -5f), Is.EqualTo(0f), "Springs push, never pull.");
        }

        // ------------------------------------------------------------------ Gearbox

        [Test]
        public void TheGearboxShiftsUpUnderPowerAndDownWhenSlowing()
        {
            var spec = Spec;
            var gearbox = new Gearbox();
            gearbox.Reset(1);
            float r = spec.suspension.wheelRadius;
            // Fast enough in first to pass the upshift point.
            float fast = spec.gearbox.upshiftRpm * 1.05f / 60f * 2f * Mathf.PI / Gearbox.OverallRatio(spec.gearbox, 1) * r;
            gearbox.Step(spec, 0.01f, fast, 1f, true, 1f);
            Assert.That(gearbox.IsShifting, Is.True);
            for (int i = 0; i < 100; i++)
                gearbox.Step(spec, 0.01f, fast, 1f, true, 1f);
            Assert.That(gearbox.Gear, Is.EqualTo(2));
            Assert.That(gearbox.DriveForce, Is.GreaterThan(0f));

            gearbox.Step(spec, 0.01f, 2f, 0f, true, 1f);
            for (int i = 0; i < 100; i++)
                gearbox.Step(spec, 0.01f, 2f, 0f, true, 1f);
            Assert.That(gearbox.Gear, Is.EqualTo(1));
        }

        [Test]
        public void ReverseOnlyFromAStandstillAndADeadEngineDrivesNothing()
        {
            var spec = Spec;
            var gearbox = new Gearbox();
            gearbox.Reset(1);
            Assert.That(gearbox.TrySelect(-1, 10f), Is.False);
            Assert.That(gearbox.TrySelect(-1, 0f), Is.True);
            gearbox.Step(spec, 0.01f, 0f, 1f, true, 1f);
            Assert.That(gearbox.DriveForce, Is.LessThan(0f), "Throttle in reverse pushes backwards.");
            gearbox.Reset(1);
            gearbox.Step(spec, 0.01f, 5f, 1f, false, 1f);
            Assert.That(gearbox.DriveForce, Is.EqualTo(0f));
            gearbox.Step(spec, 0.01f, 5f, 1f, true, 0f);
            Assert.That(gearbox.DriveForce, Is.EqualTo(0f), "No power from a dead engine.");
        }

        // ------------------------------------------------------------------ Tuning

        static TuningModifiers Mod(System.Func<TuningModifiers, TuningModifiers> f) => f(TuningModifiers.None);

        [Test]
        public void TuningScalesTheSettings()
        {
            var springs = Mod(m => { m.springScale = 1.35f; m.damperScale = 1.4f; m.antiRollScale = 1.5f; return m; });
            var head = Mod(m => { m.torqueScale = 1.08f; return m; });
            var linings = Mod(m => { m.brakeForceScale = 1.1f; m.fadeStartAdd = 60f; return m; });
            var lowered = Mod(m => { m.rideHeightAdd = -0.04f; return m; });
            var tuned = TuningRules.Apply(Spec, new[] { springs, head, linings, lowered });
            Assert.That(tuned.suspension.springRate, Is.EqualTo(Spec.suspension.springRate * 1.35f).Within(1f));
            Assert.That(tuned.suspension.antiRoll, Is.EqualTo(Spec.suspension.antiRoll * 1.5f).Within(1f));
            Assert.That(tuned.torqueScale, Is.EqualTo(1.08f).Within(1e-4f));
            Assert.That(tuned.brakes.maxForce, Is.EqualTo(Spec.brakes.maxForce * 1.1f).Within(1f));
            Assert.That(tuned.brakes.fadeStart, Is.EqualTo(Spec.brakes.fadeStart + 60f).Within(0.01f));
            Assert.That(tuned.brakes.fadeEnd, Is.EqualTo(Spec.brakes.fadeEnd + 60f).Within(0.01f));
            Assert.That(tuned.body.centerOfMassHeight, Is.LessThan(Spec.body.centerOfMassHeight));
        }

        [Test]
        public void TuningIsOrderFreeAndNothingInstalledChangesNothing()
        {
            var a = Mod(m => { m.torqueScale = 1.1f; m.redlineAdd = 200f; return m; });
            var b = Mod(m => { m.torqueScale = 1.05f; return m; });
            var ab = TuningRules.Apply(Spec, new[] { a, b });
            var ba = TuningRules.Apply(Spec, new[] { b, a });
            Assert.That(ab.torqueScale, Is.EqualTo(ba.torqueScale).Within(1e-5f));
            Assert.That(ab.engine.redlineRpm, Is.EqualTo(Spec.engine.redlineRpm + 200f));
            Assert.That(ab.gearbox.upshiftRpm, Is.GreaterThan(Spec.gearbox.upshiftRpm), "Shifts later to use the revs.");
            var none = TuningRules.Apply(Spec, new TuningModifiers[0]);
            Assert.That(none.suspension.springRate, Is.EqualTo(Spec.suspension.springRate));
            Assert.That(none.torqueScale, Is.EqualTo(1f));
        }

        [Test]
        public void BiggerDrumsFadeLater()
        {
            var drums = Mod(m => { m.brakeForceScale = 1.15f; m.brakeHeatCapacityScale = 1.35f; return m; });
            var tuned = TuningRules.Apply(Spec, new[] { drums });
            var stock = new DrumBrakes(20f);
            var big = new DrumBrakes(20f);
            for (int i = 0; i < 5; i++)
            {
                Stop(Spec, stock, 50f, 0f);
                Stop(tuned, big, 50f, 0f);
            }
            Assert.That(big.Temperature, Is.LessThan(stock.Temperature));
        }

        // ------------------------------------------------------------------ Damage

        [Test]
        public void AHoledRadiatorLeaksBoilsAndKillsTheEngine()
        {
            var d = new VehicleDamageState(DamageSettings.Default);
            Assert.That(d.IsLeaking, Is.False);
            Assert.That(d.SteamAmount, Is.EqualTo(0f));
            d.DamageRadiator(DamageSettings.Default.radiatorHealth);
            Assert.That(d.IsLeaking, Is.True);
            Assert.That(d.SteamAmount, Is.GreaterThan(0f));
            float minutes = 0f;
            while (!d.EngineDead && minutes < 20f)
            {
                for (int i = 0; i < 6000; i++)
                    d.Tick(0.01f, true, 0.8f);
                minutes += 1f;
            }
            Assert.That(d.EngineDead, Is.True, "A dry engine seizes.");
            Assert.That(minutes, Is.InRange(1f, 10f), "Long enough to get away, not to get home.");
            Assert.That(d.PowerFactor, Is.EqualTo(0f));
        }

        [Test]
        public void ShotEnginesLosePowerAndMisfire()
        {
            var d = new VehicleDamageState(DamageSettings.Default);
            Assert.That(d.PowerFactor, Is.EqualTo(1f));
            Assert.That(d.MisfireRate, Is.EqualTo(0f));
            d.DamageEngine(DamageSettings.Default.engineHealth * 0.7f);
            Assert.That(d.PowerFactor, Is.InRange(0.35f, 0.8f));
            Assert.That(d.MisfireRate, Is.GreaterThan(0f));
            Assert.That(d.SmokeAmount, Is.GreaterThan(0f));
            // About ten pistol rounds into the engine to stop it: shot to a stop, not to an explosion.
            int rounds = 0;
            var fresh = new VehicleDamageState(DamageSettings.Default);
            while (!fresh.EngineDead && rounds < 100)
            {
                fresh.DamageEngine(34f * 0.55f);
                rounds++;
            }
            Assert.That(rounds, Is.InRange(5, 20));
        }

        [Test]
        public void TyresGoFlatOnce()
        {
            var d = new VehicleDamageState(DamageSettings.Default);
            Assert.That(d.Puncture(2), Is.True);
            Assert.That(d.Puncture(2), Is.False);
            Assert.That(d.Puncture(7), Is.False);
            Assert.That(d.IsFlat(2), Is.True);
            Assert.That(d.FlatCount, Is.EqualTo(1));
        }

        // ------------------------------------------------------------------ Stop log, route

        [Test]
        public void TheStopLogRecordsAFirmStopToAStandstill()
        {
            var log = new BrakeTestLog();
            float v = 18f;
            var position = Vector3.zero;
            Assert.That(log.Step(position, v, 1f, 80f, 0f, SurfaceKind.Asphalt, false), Is.False);
            Assert.That(log.Recording, Is.True);
            bool done = false;
            while (!done)
            {
                v = Mathf.Max(0f, v - 6f * 0.01f);
                position += Vector3.forward * v * 0.01f;
                done = log.Step(position, v, 1f, 120f, 0f, SurfaceKind.Asphalt, false);
            }
            var stop = log.Last.Value;
            Assert.That(stop.startMph, Is.EqualTo(18f * VehicleController.MetersPerSecondToMph).Within(0.1f));
            Assert.That(stop.distance, Is.EqualTo(18f * 18f / 12f).Within(1f));
            Assert.That(stop.startTemperature, Is.EqualTo(80f));
            Assert.That(stop.endTemperature, Is.EqualTo(120f));

            // Letting off spoils the run.
            log.Step(position, 18f, 1f, 80f, 0f, SurfaceKind.Asphalt, false);
            log.Step(position, 17f, 0f, 80f, 0f, SurfaceKind.Asphalt, false);
            Assert.That(log.Recording, Is.False);
            Assert.That(log.Records.Count, Is.EqualTo(1));
        }

        [Test]
        public void ThePerfLapIsAClosedLoopThatSlowsForCorners()
        {
            VehicleTrackLayout.Lap(out var points, out var speeds);
            Assert.That(points.Length, Is.EqualTo(speeds.Length));
            for (int i = 0; i < points.Length; i++)
            {
                float gap = Vector3.Distance(points[i], points[(i + 1) % points.Length]);
                Assert.That(gap, Is.InRange(1f, 16f), $"Gap after point {i}.");
            }
            Assert.That(Mathf.Min(speeds), Is.LessThan(Mathf.Max(speeds)));
            Assert.That(VehicleAutopilot.Circle(Vector3.zero, 25f, 24, true)[6].x, Is.EqualTo(25f).Within(0.01f));
        }
    }
}
