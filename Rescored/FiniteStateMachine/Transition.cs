using System;

namespace Rescored.FiniteStateMachine
{
    public class Transition
    {
        public Func<bool> condition;
        public State targetState;
    }
}
