using System;

namespace AtlasPlot.Interactivity
{
    /// <summary>
    /// An event raised on an element that goes up to the containers holding it (its <see cref="FigureElement.Parent"/>,
    /// or the element hosting it), as Avalonia's routed events bubble: <see cref="FigureElement.AddHandler{TEventArgs}"/>
    /// listens to it on any of them, and a handler that sets <see cref="RoutedEventArgs.Handled"/> stops it.
    /// </summary>
    public abstract class RoutedEvent
    {
        /// <summary>Makes an event called <paramref name="name"/>, declared by <paramref name="ownerType"/>.</summary>
        protected RoutedEvent(string name, Type ownerType)
        {
            Name = name;
            OwnerType = ownerType;
        }

        /// <summary>The name of the event, such as "Drop".</summary>
        public string Name { get; private set; }

        /// <summary>The type that declares it.</summary>
        public Type OwnerType { get; private set; }

        /// <inheritdoc/>
        public override string ToString() { return OwnerType.Name + "." + Name; }
    }

    /// <summary>A routed event whose handlers get <typeparamref name="TEventArgs"/>.</summary>
    public sealed class RoutedEvent<TEventArgs> : RoutedEvent where TEventArgs : RoutedEventArgs
    {
        /// <summary>Makes an event called <paramref name="name"/>, declared by <paramref name="ownerType"/>.</summary>
        public RoutedEvent(string name, Type ownerType) : base(name, ownerType) { }
    }

    /// <summary>The arguments of a routed event.</summary>
    public class RoutedEventArgs : EventArgs
    {
        /// <summary>Arguments of no event yet (<see cref="FigureElement.RaiseEvent"/> needs <see cref="RoutedEvent"/>).</summary>
        public RoutedEventArgs() { }

        /// <summary>Arguments of <paramref name="routedEvent"/>, raised on <paramref name="source"/>.</summary>
        public RoutedEventArgs(RoutedEvent routedEvent, FigureElement source)
        {
            RoutedEvent = routedEvent;
            Source = source;
        }

        /// <summary>The event raised.</summary>
        public RoutedEvent RoutedEvent { get; set; }

        /// <summary>The element it was raised on (the containers above it hear it after).</summary>
        public FigureElement Source { get; set; }

        /// <summary>Set it to stop the event: the containers above do not hear it, unless they asked for handled events too.</summary>
        public bool Handled { get; set; }
    }
}
