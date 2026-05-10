using System.Collections.Generic;

namespace Rescored
{
    public interface IEventWrapper
    {
        void Add();
        void Remove();
    }

    public class EventVoidWrapper : IEventWrapper
    {
        private EventVoid eventVoid;
        private EventVoid.OnEvent handler;

        public EventVoidWrapper(EventVoid eventVoid, EventVoid.OnEvent handler)
        {
            this.eventVoid = eventVoid;
            this.handler = handler;
        }

        public void Add()
        {
            eventVoid.Add(handler);
        }

        public void Remove()
        {
            eventVoid.Remove(handler);
        }
    }

    public class EventDataWrapper<T> : IEventWrapper
    {
        private EventData<T> eventData;
        private EventData<T>.OnEvent handler;

        public EventDataWrapper(EventData<T> eventData, EventData<T>.OnEvent handler)
        {
            this.eventData = eventData;
            this.handler = handler;
        }

        public void Add()
        {
            eventData.Add(handler);
        }

        public void Remove()
        {
            eventData.Remove(handler);
        }
    }

    public class EventDataWrapper<T, U> : IEventWrapper
    {
        private EventData<T, U> eventData;
        private EventData<T, U>.OnEvent handler;

        public EventDataWrapper(EventData<T, U> eventData, EventData<T, U>.OnEvent handler)
        {
            this.eventData = eventData;
            this.handler = handler;
        }

        public void Add()
        {
            eventData.Add(handler);
        }

        public void Remove()
        {
            eventData.Remove(handler);
        }
    }

    public class EventContainer
    {
        public List<IEventWrapper> handlers = new List<IEventWrapper>();

        public void Add<T>(EventData<T> eventData, EventData<T>.OnEvent handler)
        {
            handlers.Add(new EventDataWrapper<T>(eventData, handler));
            eventData.Add(handler);
        }

        public void Add<T, U>(EventData<T, U> eventData, EventData<T, U>.OnEvent handler)
        {
            handlers.Add(new EventDataWrapper<T, U>(eventData, handler));
            eventData.Add(handler);
        }

        public void Add(EventVoid eventData, EventVoid.OnEvent handler)
        {
            handlers.Add(new EventVoidWrapper(eventData, handler));
            eventData.Add(handler);
        }

        public void Clear()
        {
            foreach (var handler in handlers)
                handler.Remove();

            handlers.Clear();
        }
    }
}
