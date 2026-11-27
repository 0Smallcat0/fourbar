using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>Self-test of the demo tour: every step runs, opens what it should, shows the same results every time.</summary>
    static class TourTest
    {
        /// <summary>Without Application.Run nothing brings the reports of Progress&lt;T&gt; and the continuations of await back to this thread; the pump does.</summary>
        /// <summary>Runs what the code under test posts to "the user interface thread" when the test pumps it (no Application.Run here).</summary>
        sealed class Pump : SynchronizationContext
        {
            readonly System.Collections.Concurrent.ConcurrentQueue<KeyValuePair<SendOrPostCallback, object>> queue = new System.Collections.Concurrent.ConcurrentQueue<KeyValuePair<SendOrPostCallback, object>>();
            public override void Post(SendOrPostCallback d, object state) { queue.Enqueue(new KeyValuePair<SendOrPostCallback, object>(d, state)); }
            public override SynchronizationContext CreateCopy() { return this; }
            public void Drain()
            {
                KeyValuePair<SendOrPostCallback, object> item;
                while (queue.TryDequeue(out item)) item.Key(item.Value);
            }
        }

        static readonly Pump pump = new Pump();
        static readonly List<string> UiErrors = new List<string>();
        static bool hooked;

        static void EnsureContext()
        {
            if (!hooked)
            {
                hooked = true;
                Application.ThreadException += (s, e) => { lock (UiErrors) UiErrors.Add(e.Exception.ToString()); };   // an error in an event handler is a failure of the test, not a dialog that blocks it
            }
            if (SynchronizationContext.Current != pump) SynchronizationContext.SetSynchronizationContext(pump);
        }

        public static void Wait(Task t)
        {
            DateTime end = DateTime.Now.AddSeconds(120);
            while (!t.IsCompleted && DateTime.Now < end) { pump.Drain(); Application.DoEvents(); Thread.Sleep(5); }
            if (!t.IsCompleted) throw new TimeoutException("a tour step did not finish");
            t.GetAwaiter().GetResult();
        }

        static int Others(MainForm main, TourForm tour)
        {
            return Application.OpenForms.Cast<Form>().Count(f => f != main && f != tour);
        }

        /// <summary>Text and windows of every step must fit in the current language (called by the language test).</summary>
        public static void Layout(List<string> problems)
        {
            SynchronizationContext before = SynchronizationContext.Current;
            MainForm.PreviewWithoutPrinter = true;
            try { LayoutCore(problems); }
            finally { MainForm.PreviewWithoutPrinter = false; SynchronizationContext.SetSynchronizationContext(before); }      // the self test also runs inside the real program
        }

        static void LayoutCore(List<string> problems)
        {
            EnsureContext();
            using (MainForm main = new MainForm())
            {
                main.Show();
                TourForm tour = new TourForm(main);
                tour.Begin();
                for (int i = 0; i < tour.StepCount; i++)
                {
                    Wait(tour.Go(i));
                    LangTest.Inspect(tour, "demo tour, step " + (i + 1), problems);
                    foreach (Form f in Application.OpenForms.Cast<Form>().Where(f => f != main && f != tour && !(f is PrintPreviewDialog)).ToList())   // the system preview window is not ours to lay out
                        LangTest.Inspect(f, "demo tour, step " + (i + 1) + ": " + f.GetType().Name, problems);
                }
                tour.Close();
                main.Close();
            }
        }

        public static void Run(StringBuilder log, Action<string, bool> check)
        {
            SynchronizationContext before = SynchronizationContext.Current;
            MainForm.PreviewWithoutPrinter = true;
            try { RunCore(log, check); }
            finally { MainForm.PreviewWithoutPrinter = false; SynchronizationContext.SetSynchronizationContext(before); }
        }

        static void RunCore(StringBuilder log, Action<string, bool> check)
        {
            EnsureContext();
            bool saved = Loc.Chinese;
            Loc.Chinese = false;
            try
            {
                int baseline = Application.OpenForms.Count;
                List<int> opened = new List<int>();
                string first, second;
                using (MainForm main = new MainForm())
                {
                    main.Show();
                    TourForm tour = new TourForm(main);
                    tour.Begin();
                    for (int i = 0; i < tour.StepCount; i++) { Wait(tour.Go(i)); opened.Add(Others(main, tour)); }
                    check("the tour has 11 steps and every one of them runs", tour.StepCount == 11 && opened.Count == 11);
                    log.AppendLine("  windows open at each step: " + string.Join(" ", opened));
                    check("each step opens the windows it talks about (path search, function synthesis, gate challenge, library, print preview)",
                        opened.SequenceEqual(new[] { 0, 0, 0, 1, 0, 1, 1, 1, 1, 0, 0 }));
                    Wait(tour.Go(9));
                    check("the undo step ends with the crank back at 40 and Redo available", main.Design.R2 == 40 && main.CanRedo);
                    first = DesignStore.Serialize(tour.Found);
                    Wait(tour.Go(0));
                    check("going back to the first step puts the main window into its fixed state again", DesignStore.Serialize(main.Design) == DesignStore.Serialize(new Linkage()));
                    tour.PressKey(Keys.Right); int afterRight = tour.Index;
                    tour.PressKey(Keys.Left); int afterLeft = tour.Index;
                    tour.PressKey(Keys.Left); int atStart = tour.Index;
                    check("the arrow keys go to the next and the previous step and stop at the first one", afterRight == 1 && afterLeft == 0 && atStart == 0);
                    tour.Close();
                    check("closing the tour closes every window it opened", Others(main, tour) == 0);
                    main.Close();
                }
                EnsureContext();                      // closing a window may have removed the context again
                using (MainForm main = new MainForm())
                {
                    main.Show();
                    TourForm tour = new TourForm(main);
                    tour.Begin();
                    Wait(tour.Go(3));
                    second = DesignStore.Serialize(tour.Found);
                    tour.Close();
                    main.Close();
                }
                log.AppendLine("  path found by the tour: " + first.Replace("\n", " "));
                check("the path search of the tour finds the same mechanism every time", first == second && first.Length > 0);
                check("no window is left open after the tour", Application.OpenForms.Count == baseline);
                lock (UiErrors) foreach (string e in UiErrors) log.AppendLine("  UI error: " + e);
                lock (UiErrors) check("no error was thrown inside a window while the tour ran", UiErrors.Count == 0);
            }
            finally { Loc.Chinese = saved; }
        }
    }
}