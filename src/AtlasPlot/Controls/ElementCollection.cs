using System;
using System.Collections;
using System.Collections.Generic;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// The children of a container (<see cref="ContainerElement.Children"/>), in order: what is added joins the
    /// container and its figure, what is removed leaves both.
    /// </summary>
    public sealed class ElementCollection : IReadOnlyList<FigureElement>
    {
        private readonly ContainerElement owner;
        // never changed in place, as the elements of a figure: a frame may be going over it on another thread
        private volatile List<FigureElement> list = new List<FigureElement>();
        private readonly object listLock = new object();

        private T Change<T>(Func<List<FigureElement>, T> change)
        {
            lock (listLock)
            {
                var copy = new List<FigureElement>(list);
                T result = change(copy);
                list = copy;
                return result;
            }
        }

        internal ElementCollection(ContainerElement owner) { this.owner = owner; }

        /// <summary>The child at <paramref name="index"/>.</summary>
        public FigureElement this[int index] { get { return list[index]; } }

        /// <summary>How many there are.</summary>
        public int Count { get { return list.Count; } }

        /// <summary>Adds <paramref name="child"/> at the end.</summary>
        public void Add(FigureElement child) { owner.Add(child); }

        /// <summary>Adds each of <paramref name="children"/>, in order.</summary>
        public void AddRange(IEnumerable<FigureElement> children) { foreach (FigureElement c in children) owner.Add(c); }

        /// <summary>Puts <paramref name="child"/> at <paramref name="index"/>.</summary>
        public void Insert(int index, FigureElement child)
        {
            if (index < 0 || index > list.Count) throw new ArgumentOutOfRangeException(nameof(index));
            owner.Add(child);
            Change(l =>
            {
                l.Remove(child);
                l.Insert(Math.Min(index, l.Count), child);
                return true;
            });
            owner.OnChildrenChanged();
            owner.Invalidate();
        }

        /// <summary>Moves the child at <paramref name="oldIndex"/> to <paramref name="newIndex"/>, the others closing up.</summary>
        public void Move(int oldIndex, int newIndex)
        {
            if (oldIndex < 0 || oldIndex >= list.Count) throw new ArgumentOutOfRangeException(nameof(oldIndex));
            if (newIndex < 0 || newIndex >= list.Count) throw new ArgumentOutOfRangeException(nameof(newIndex));
            if (oldIndex == newIndex) return;
            Change(l =>
            {
                FigureElement child = l[oldIndex];
                l.RemoveAt(oldIndex);
                l.Insert(newIndex, child);
                return true;
            });
            owner.OnChildrenChanged();
            owner.Invalidate();
        }

        /// <summary>Takes <paramref name="child"/> out; false when it is not here.</summary>
        public bool Remove(FigureElement child) { return owner.Remove(child); }

        /// <summary>Takes out the child at <paramref name="index"/>.</summary>
        public void RemoveAt(int index) { owner.Remove(list[index]); }

        /// <summary>Takes them all out.</summary>
        public void Clear() { while (list.Count > 0) owner.Remove(list[list.Count - 1]); }

        /// <summary>True if <paramref name="child"/> is here.</summary>
        public bool Contains(FigureElement child) { return list.Contains(child); }

        /// <summary>Where <paramref name="child"/> is (-1: not here).</summary>
        public int IndexOf(FigureElement child) { return list.IndexOf(child); }

        internal void Append(FigureElement child) { if (!list.Contains(child)) Change(l => { l.Add(child); return true; }); }

        internal bool Drop(FigureElement child) { return list.Contains(child) && Change(l => l.Remove(child)); }

        /// <inheritdoc/>
        public IEnumerator<FigureElement> GetEnumerator() { return list.GetEnumerator(); }

        IEnumerator IEnumerable.GetEnumerator() { return list.GetEnumerator(); }
    }
}
