// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Generic;
using Microsoft.Diagnostics.Runtime.AbstractDac;
using Microsoft.Diagnostics.Runtime.DacInterface;

namespace Microsoft.Diagnostics.Runtime.DacImplementation
{
    internal sealed class DacGCHeapWalker : IAbstractGCHeapWalker, IAbstractGCFinalizerWalker, IAbstractGCOomWalker
    {
        private const int ObjectBatchSize = 4096;

        private readonly SOSGCHeapWalk _heapWalk;
        private readonly object _syncRoot;
        private readonly TargetProperties _target;

        public DacGCHeapWalker(SOSGCHeapWalk heapWalk, object syncRoot, TargetProperties target)
        {
            _heapWalk = heapWalk;
            _syncRoot = syncRoot;
            _target = target;

            lock (_syncRoot)
                GCName = _heapWalk.GetGCName() ?? "unknown";
        }

        public string GCName { get; }

        public IEnumerable<GCHeapRangeInfo> EnumerateHeapRanges()
        {
            SOSGCHeapRange[] ranges;
            lock (_syncRoot)
                ranges = _heapWalk.GetHeapRanges();

            GCHeapRangeInfo[] result = new GCHeapRangeInfo[ranges.Length];
            for (int i = 0; i < ranges.Length; i++)
            {
                result[i] = new GCHeapRangeInfo
                {
                    Start = ranges[i].Start.ToAddress(_target),
                    End = ranges[i].End.ToAddress(_target),
                    Kind = ranges[i].Kind <= (uint)GCHeapRangeKind.NonGC ? (GCHeapRangeKind)ranges[i].Kind : GCHeapRangeKind.Normal,
                    Generation = ranges[i].Generation,
                    IsPartial = (ranges[i].Flags & 1) != 0,
                };
            }

            return result;
        }

        public IEnumerable<GCHeapObjectInfo> EnumerateObjects(ulong rangeStart)
        {
            ClrDataAddress start = ClrDataAddress.FromTargetAddress(rangeStart, _target);
            ClrDataAddress next = ClrDataAddress.Null;
            SOSGCHeapObject[] buffer = new SOSGCHeapObject[ObjectBatchSize];
            bool done = false;
            while (!done)
            {
                int count;
                lock (_syncRoot)
                    count = _heapWalk.GetHeapRangeObjects(start, next, buffer, out done);

                if (count <= 0)
                    yield break;

                for (int i = 0; i < count; i++)
                {
                    GCHeapObjectInfo obj = ToObjectInfo(buffer[i]);
                    yield return obj;
                    if (!obj.IsValid)
                        yield break;
                }

                GCHeapObjectInfo last = ToObjectInfo(buffer[count - 1]);
                next = ClrDataAddress.FromTargetAddress(last.Address + last.Size, _target);
            }
        }

        public bool TryFindContainingObject(ulong address, out GCHeapObjectInfo obj)
        {
            SOSGCHeapObject found;
            bool result;
            lock (_syncRoot)
                result = _heapWalk.FindContainingObject(ClrDataAddress.FromTargetAddress(address, _target), out found);

            obj = result ? ToObjectInfo(found) : default;
            return result;
        }

        public IEnumerable<GCFinalizableObjectInfo> EnumerateFinalizableObjects()
        {
            uint startAt = 0;
            SOSGCFinalizableObject[] buffer = new SOSGCFinalizableObject[ObjectBatchSize];
            bool done = false;
            while (!done)
            {
                int count;
                lock (_syncRoot)
                    count = _heapWalk.GetFinalizableObjects(startAt, buffer, out done);

                if (count < 0)
                    yield break;
                if (count == 0)
                    yield break;

                for (int i = 0; i < count; i++)
                {
                    SOSGCFinalizableObject item = buffer[i];
                    yield return new GCFinalizableObjectInfo(
                        item.Address.ToAddress(_target),
                        item.RootAddress.ToAddress(_target),
                        item.Generation,
                        (GCFinalizableObjectState)item.State,
                        (item.Flags & 1) != 0,
                        (item.Flags & 2) != 0);
                }

                startAt = checked(startAt + (uint)count);
            }
        }

        public bool? IsFinalizationQueueComplete()
        {
            lock (_syncRoot)
                return _heapWalk.IsFinalizationQueueComplete();
        }

        public ClrGCOutOfMemoryInfo? GetOutOfMemoryInfo()
        {
            SOSGCHeapOutOfMemoryData? info;
            lock (_syncRoot)
                info = _heapWalk.GetOutOfMemoryInfo();

            if (info is null)
                return null;

            ClrGCOutOfMemoryDetail[] details = new ClrGCOutOfMemoryDetail[info.Details.Count];
            for (int i = 0; i < details.Length; i++)
            {
                SOSGCHeapOutOfMemoryDetail detail = info.Details[i];
                details[i] = new ClrGCOutOfMemoryDetail(detail.Name, detail.Value);
            }

            return new ClrGCOutOfMemoryInfo(
                info.Reason,
                info.RequestedSize,
                info.GCIndex,
                info.IsLargeObject,
                info.IsPinnedObject,
                details);
        }

        private GCHeapObjectInfo ToObjectInfo(in SOSGCHeapObject obj) => new()
        {
            Address = obj.Address.ToAddress(_target),
            MethodTable = obj.MethodTable.ToAddress(_target),
            Size = obj.Size,
        };
    }
}
