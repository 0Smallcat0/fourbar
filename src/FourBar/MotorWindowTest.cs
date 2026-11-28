using System;
using System.Threading;

namespace FourBar
{
    /// <summary>Time simulation of a design whose loads act only inside a crank-angle window.</summary>
    static class MotorWindowTest
    {
        public static void Run(Action<string, bool> check)
        {
            Linkage m = new Linkage { D = 100, R2 = 40, R3 = 90, R4 = 70 };
            DynamicsParameters d = m.Dynamics;
            d.ForceX = 7; d.ForceY = -11; d.LoadTorque = 0.15; d.Payload = 0.4;
            d.WindowEnabled = true; d.WindowStartDeg = 30; d.WindowEndDeg = 200;
            MotorParameters p = new MotorParameters { StallTorque = 2, NoLoadRpm = 300, Flywheel = 0.004, Friction = 0.01, Step = 0.001, Duration = 3 };
            MotorResult run = MotorSimulation.Run(m, p, 0, 0, CancellationToken.None);
            check("a load window does not make the simulation reject its time step", run.Error == null && run.Samples.Count > 2000);
            double worst = 0;
            foreach (MotorSample s in run.Samples)
            {
                DynamicsResult inverse = Dynamics.Solve(m, m.Dynamics, s.Q, s.Speed, s.Acceleration);
                worst = inverse.Valid ? Math.Max(worst, Math.Abs(inverse.InputTorque + p.Flywheel * s.Acceleration + p.Friction * s.Speed - s.Torque)) : double.PositiveInfinity;
            }
            check("a simulation with a load window still reproduces the motor torque by inverse dynamics", run.Error == null && worst < 1e-8);
            check("the window edges are found modulo 360 degrees", MotorSimulation.CrossesLoadEdge(d, 0, 0.4) == false && MotorSimulation.CrossesLoadEdge(d, 0.4, 0.6) == true
                && MotorSimulation.CrossesLoadEdge(d, 2 * Math.PI + 0.4, 2 * Math.PI + 0.6) && MotorSimulation.CrossesLoadEdge(d, 3.4, 3.6) && !MotorSimulation.CrossesLoadEdge(d, 1.0, 3.0));
            d.WindowEnabled = false;
            check("without a window no step is exempt from the step check", !MotorSimulation.CrossesLoadEdge(d, 0, 20));
        }
    }
}
