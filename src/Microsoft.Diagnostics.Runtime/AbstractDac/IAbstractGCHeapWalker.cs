// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Generic;

namespace Microsoft.Diagnostics.Runtime.AbstractDac
{
    /// <summary>
    /// This interface is used to walk the heap of a GC that does not have the data structures
    /// of the standard CoreCLR GC (generation tables, segments, ...). Such a GC describes its heap
    /// with ranges and parses the objects of a range itself.
    ///
    /// This interface is optional. When it is not present, the heap is walked using the
    /// segments reported by <see cref="IAbstractHeap"/>.
    ///
    /// This interface is not "stable" and may change even in minor or patch
    /// versions of ClrMD.
    /// </summary>
    public interface IAbstractGCHeapWalker
    {
        /// <summary>
        /// The name of the GC, for example "satori".
        /// </summary>
        string GCName { get; }

        /// <summary>
        /// Enumerates the ranges of the heap that contain objects.
        /// </summary>
        IEnumerable<GCHeapRangeInfo> EnumerateHeapRanges();

        /// <summary>
        /// Enumerates the objects of the range that starts at <paramref name="rangeStart"/> in address order,
        /// including free objects. If the heap cannot be parsed, the last object returned is not valid.
        /// </summary>
        IEnumerable<GCHeapObjectInfo> EnumerateObjects(ulong rangeStart);

        /// <summary>
        /// Finds the object that contains an address. Free objects are not reported.
        /// </summary>
        bool TryFindContainingObject(ulong address, out GCHeapObjectInfo obj);
    }

    internal interface IAbstractGCFinalizerWalker
    {
        bool? IsFinalizationQueueComplete();
        IEnumerable<GCFinalizableObjectInfo> EnumerateFinalizableObjects();
    }

    internal interface IAbstractGCOomWalker
    {
        ClrGCOutOfMemoryInfo? GetOutOfMemoryInfo();
    }

    internal enum GCFinalizableObjectState
    {
        Registered,
        Ready,
    }

    internal readonly record struct GCFinalizableObjectInfo(
        ulong Address,
        ulong RootAddress,
        int Generation,
        GCFinalizableObjectState State,
        bool IsCritical,
        bool IsPartial);

    public enum GCHeapRangeKind
    {
        Normal,
        Large,
        Pinned,
        NonGC,
    }

    public struct GCHeapRangeInfo
    {
        public ulong Start { get; set; }
        public ulong End { get; set; }
        public GCHeapRangeKind Kind { get; set; }

        /// <summary>
        /// The generation of the objects in the range, or -1 when it is not the same for all objects.
        /// </summary>
        public int Generation { get; set; }

        /// <summary>
        /// True if some objects in the range may not be enumerable, for example because an allocation was in progress.
        /// </summary>
        public bool IsPartial { get; set; }
    }

    public struct GCHeapObjectInfo
    {
        public ulong Address { get; set; }

        /// <summary>
        /// The method table of the object, or 0 if the heap could not be parsed at <see cref="Address"/>.
        /// </summary>
        public ulong MethodTable { get; set; }
        public ulong Size { get; set; }

        public readonly bool IsValid => MethodTable != 0 && Size != 0;
    }
}
