using System;
using System.Collections.Generic;
using System.Drawing;

namespace FourBar
{
    /// <summary>What undo and redo keep: the design with its name and the target path that is shown with it (not the crank angle or the view).</summary>
    internal sealed class DesignState
    {
        public Linkage Model;
        public string Name;
        public string Key;          // English key of a name the program made up (null for a name the user chose)
        public PointF[] Target;

        public bool SameAs(DesignState other)
        {
            return other != null && DesignStore.Serialize(Model) == DesignStore.Serialize(other.Model)
                && Name == other.Name && Key == other.Key && ReferenceEquals(Target, other.Target);
        }
    }

    /// <summary>The two stacks behind Edit > Undo and Edit > Redo. A new edit empties the redo stack.</summary>
    internal sealed class History
    {
        public const int Limit = 200;
        readonly List<DesignState> undo = new List<DesignState>();
        readonly List<DesignState> redo = new List<DesignState>();

        public bool CanUndo { get { return undo.Count > 0; } }
        public bool CanRedo { get { return redo.Count > 0; } }
        public int UndoCount { get { return undo.Count; } }
        public int RedoCount { get { return redo.Count; } }

        /// <summary>Remember the state from before an edit.</summary>
        public void Record(DesignState before)
        {
            undo.Add(before);
            if (undo.Count > Limit) undo.RemoveAt(0);
            redo.Clear();
        }

        /// <summary>The state to go back to (the current one is kept for redo), or null when there is nothing to undo.</summary>
        public DesignState Undo(DesignState current)
        {
            if (undo.Count == 0) return null;
            DesignState back = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            redo.Add(current);
            return back;
        }

        public DesignState Redo(DesignState current)
        {
            if (redo.Count == 0) return null;
            DesignState forward = redo[redo.Count - 1];
            redo.RemoveAt(redo.Count - 1);
            undo.Add(current);
            return forward;
        }

        public void Clear() { undo.Clear(); redo.Clear(); }
    }
}
