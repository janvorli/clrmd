// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.Diagnostics.Runtime.AbstractDac;
using Microsoft.Diagnostics.Runtime.Interfaces;

namespace Microsoft.Diagnostics.Runtime
{
    public class ClrOutOfMemoryInfo : IClrOutOfMemoryInfo
    {
        internal ClrOutOfMemoryInfo(in OomInfo oomData)
        {
            Reason = oomData.Reason;
            GetMemoryFailure = oomData.GetMemoryFailure;
            IsLargeObjectHeap = oomData.IsLOH;
            AllocSize = oomData.AllocSize;
            AvailablePageFileMB = oomData.AvailablePageFileMB;
            GCIndex = oomData.GCIndex;
            Size = oomData.Size;
        }

        public OutOfMemoryReason Reason { get; }
        public GetMemoryFailureReason GetMemoryFailure { get; }
        public bool IsLargeObjectHeap { get; }
        public ulong AllocSize { get; }
        public ulong AvailablePageFileMB { get; }
        public ulong GCIndex { get; }
        public ulong Size { get; }
    }

    /// <summary>
    /// Describes a named value recorded by a non-standard garbage collector when an allocation failed.
    /// </summary>
    public readonly record struct ClrGCOutOfMemoryDetail
    {
        /// <summary>
        /// Initializes a named out-of-memory detail.
        /// </summary>
        /// <param name="Name">The name of the detail.</param>
        /// <param name="Value">The value of the detail.</param>
        public ClrGCOutOfMemoryDetail(string Name, ulong Value)
        {
            this.Name = Name;
            this.Value = Value;
        }

        /// <summary>
        /// Deconstructs this detail into its name and value.
        /// </summary>
        /// <param name="Name">Receives the name of the detail.</param>
        /// <param name="Value">Receives the value of the detail.</param>
        public void Deconstruct(out string Name, out ulong Value)
        {
            Name = this.Name;
            Value = this.Value;
        }

        /// <summary>
        /// Gets the name of the detail.
        /// </summary>
        public string Name { get; init; }

        /// <summary>
        /// Gets the value of the detail.
        /// </summary>
        public ulong Value { get; init; }
    }

    /// <summary>
    /// Describes the most recent allocation failure recorded by a non-standard garbage collector.
    /// </summary>
    public sealed class ClrGCOutOfMemoryInfo
    {
        internal ClrGCOutOfMemoryInfo(
            string reason,
            ulong requestedSize,
            ulong gcIndex,
            bool isLargeObject,
            bool isPinnedObject,
            IReadOnlyList<ClrGCOutOfMemoryDetail> details)
        {
            Reason = reason;
            RequestedSize = requestedSize;
            GCIndex = gcIndex;
            IsLargeObject = isLargeObject;
            IsPinnedObject = isPinnedObject;
            Details = ImmutableArray.CreateRange(details);
        }

        /// <summary>
        /// Gets the collector-specific explanation for the allocation failure.
        /// </summary>
        public string Reason { get; }

        /// <summary>
        /// Gets the size, in bytes, of the failed allocation request.
        /// </summary>
        public ulong RequestedSize { get; }

        /// <summary>
        /// Gets the collection count when the allocation failure was recorded.
        /// </summary>
        public ulong GCIndex { get; }

        /// <summary>
        /// Gets a value indicating whether the failed request was for a large object.
        /// </summary>
        public bool IsLargeObject { get; }

        /// <summary>
        /// Gets a value indicating whether the failed request was for a pinned object.
        /// </summary>
        public bool IsPinnedObject { get; }

        /// <summary>
        /// Gets the named values recorded with the allocation failure.
        /// </summary>
        public ImmutableArray<ClrGCOutOfMemoryDetail> Details { get; }
    }
}