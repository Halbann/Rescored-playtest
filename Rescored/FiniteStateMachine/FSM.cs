using System.Collections.Generic;

namespace Rescored.FiniteStateMachine
{
    public class FSM
    {
        public State Current { get; private set; }
        public Dictionary<string, State> states = new Dictionary<string, State>();

        public void ChangeState(State newState)
        {
            Current?.onExit?.Invoke();
            Current = newState;
            Current?.onEntry?.Invoke();
        }

        public void SetState(string name)
        {
            if (states.TryGetValue(name, out var state))
                ChangeState(state);
        }

        public void Add(State state)
        {
            states[state.name] = state;
        }

        public void Remove(string name)
        {
            if (states.TryGetValue(name, out var state))
            {
                if (Current == state)
                    Current = null;

                states.Remove(name);
            }
        }

        public void PerFrame()
        {
            Current?.perFrame?.Invoke();
        }

        public void Update()
        {
            if (Current == null)
                return;

            Current.onUpdate?.Invoke();

            foreach (var transition in Current.transitions)
            {
                // Both condition and isValid default to true.
                if (transition.targetState.precondition?.Invoke() ?? true)
                    if (transition.condition?.Invoke() ?? true)
                    {
                        ChangeState(transition.targetState);
                        break;
                    }
            }
        }
    }
}
