using System;
using System.Collections.Generic;

namespace Rescored.FiniteStateMachine
{
    public class State
    {
        public string name;

        public HashSet<Transition> transitions = new HashSet<Transition>();

        public Action onEntry;
        public Action onExit;
        public Action onUpdate;
        public Action perFrame;
        public Func<bool> precondition; // Must be true for any transition targeting this state to be considered.
        public Func<bool> distinction; // Reflects the naturual non-overlapping condition of this state. Used for initial state resolution and can be called in conditions.
    }
}
