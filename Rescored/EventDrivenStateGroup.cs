using System;
using UnityEngine;

namespace Rescored
{
    // Wrapper for Wwise events in Rescored that are used to set a state. Prevents spam.
    // Events are used instead of directly controlling states because they allow side effects
    // like a delayed transition back to a default state, playing stingers, etc.
    public class EventDrivenStateGroup<T> where T : Enum
    {
        private readonly WwiseWrapper wwise;
        private readonly string stateGroup;
        private readonly string prefix;
        private readonly T noneValue;

        public T LastPosted { get; private set; }
        private bool hasPosted;

        public EventDrivenStateGroup(WwiseWrapper wwise, string stateGroup, string prefix)
        {
            this.wwise = wwise;
            this.prefix = prefix;
            this.stateGroup = stateGroup;
            noneValue = default;

            Debug.Assert(Enum.GetNames(typeof(T))[0] == "None", "State groups must have None as the first enum entry");
        }

        public void Set(T state)
        {
            if (state.Equals(noneValue))
            {
                Clear();
                return;
            }

            if (hasPosted && state.Equals(LastPosted))
                return;

            LastPosted = state;
            hasPosted = true;

            wwise.PostEvent(prefix + state.ToString());
        }

        public void Clear()
        {
            if (hasPosted && LastPosted.Equals(noneValue))
                return;

            LastPosted = noneValue;
            hasPosted = true;

            wwise.SetState(stateGroup, "None");
        }
    }
}