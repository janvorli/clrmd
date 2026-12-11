// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Diagnostics.Runtime.Utilities;

namespace Microsoft.Diagnostics.Runtime.DacInterface
{
    /// <summary>
    /// Collector-neutral access to the GC heap of GCs that do not have the data structures of the CoreCLR GC.
    /// The DAC only exposes this interface for such GCs.
    /// This is an undocumented, untested, and unsupported interface.  Do not use directly.
    /// </summary>
    internal sealed unsafe class SOSGCHeapWalk : CallableCOMWrapper
    {
        internal static readonly Guid IID_ISOSGCHeapWalk = new("e4e74ee4-41b0-432a-b4ab-a0cc8bbe913c");

        public SOSGCHeapWalk(IntPtr ptr)
            : base(IID_ISOSGCHeapWalk, ptr)
        {
        }

        private ref readonly ISOSGCHeapWalkVTable VTable => ref Unsafe.AsRef<ISOSGCHeapWalkVTable>(_vtable);

        public string? GetGCName()
        {
            HResult hr = VTable.GetGCName(Self, 0, null, out uint needed);
            if (!hr || needed == 0)
                return null;

            char[] buffer = new char[needed];
            fixed (char* pBuffer = buffer)
            {
                hr = VTable.GetGCName(Self, needed, pBuffer, out needed);
                if (!hr || needed == 0)
                    return null;
            }

            return new string(buffer, 0, (int)needed - 1);
        }

        public bool GetHeapInfo(out SOSGCHeapInfo info)
        {
            info = default;
            fixed (SOSGCHeapInfo* pInfo = &info)
                return VTable.GetHeapInfo(Self, pInfo) == HResult.S_OK;
        }

        public SOSGCHeapRange[] GetHeapRanges()
        {
            HResult hr = VTable.GetHeapRanges(Self, 0, null, out uint needed);
            if (!hr || needed == 0)
                return Array.Empty<SOSGCHeapRange>();

            SOSGCHeapRange[] ranges = new SOSGCHeapRange[needed];
            fixed (SOSGCHeapRange* pRanges = ranges)
            {
                hr = VTable.GetHeapRanges(Self, needed, pRanges, out needed);
                if (!hr)
                    return Array.Empty<SOSGCHeapRange>();
            }

            // The heap of a live process may have changed between the calls.
            if (needed < ranges.Length)
                Array.Resize(ref ranges, (int)needed);

            return ranges;
        }

        /// <summary>
        /// Gets the next objects of the range that starts at <paramref name="rangeStart"/>.
        /// </summary>
        /// <returns>The number of objects written to <paramref name="objects"/>, or -1 on failure.</returns>
        public int GetHeapRangeObjects(ClrDataAddress rangeStart, ClrDataAddress startAt, SOSGCHeapObject[] objects, out bool done)
        {
            done = true;
            fixed (SOSGCHeapObject* pObjects = objects)
            {
                HResult hr = VTable.GetHeapRangeObjects(Self, rangeStart.ToInteropAddress(), startAt.ToInteropAddress(), (uint)objects.Length, pObjects, out uint fetched);
                if (!hr)
                    return -1;

                done = hr.Value == HResult.S_FALSE;
                return (int)fetched;
            }
        }

        public bool FindContainingObject(ClrDataAddress address, out SOSGCHeapObject obj)
        {
            obj = default;
            fixed (SOSGCHeapObject* pObj = &obj)
                return VTable.FindContainingObject(Self, address.ToInteropAddress(), pObj) == HResult.S_OK;
        }

        public int GetFinalizableObjects(uint startAt, SOSGCFinalizableObject[] objects, out bool done)
        {
            done = true;
            fixed (SOSGCFinalizableObject* pObjects = objects)
            {
                HResult hr = VTable.GetFinalizableObjects(Self, startAt, (uint)objects.Length, pObjects, out uint fetched);
                if (!hr)
                    return -1;

                done = hr.Value == HResult.S_FALSE;
                return (int)fetched;
            }
        }

        public bool? IsFinalizationQueueComplete()
        {
            const int PartialSnapshot = 2;
            int result = VTable.GetFinalizableObjects(Self, uint.MaxValue, 0, null, out _);
            return result switch
            {
                HResult.S_OK => true,
                PartialSnapshot => false,
                _ => null,
            };
        }

        public SOSGCHeapOutOfMemoryData? GetOutOfMemoryInfo()
        {
            SOSGCHeapOutOfMemoryInfoNative info = default;
            if (VTable.GetOutOfMemoryInfo(Self, &info) != HResult.S_OK)
                return null;
            if (info.DetailCount > 8)
                return null;

            string reason;
            SOSGCHeapOutOfMemoryDetail[] details = new SOSGCHeapOutOfMemoryDetail[info.DetailCount];
            char* reasonBuffer = info.Reason;
            char* names = info.DetailNames;
            ulong* values = info.DetailValues;
            reason = new string(reasonBuffer);
            for (int i = 0; i < details.Length; i++)
            {
                details[i] = new SOSGCHeapOutOfMemoryDetail(
                    new string(names + i * 64),
                    values[i]);
            }

            return new SOSGCHeapOutOfMemoryData(
                reason,
                info.RequestedSize,
                info.GCIndex,
                (info.Flags & 1) != 0,
                (info.Flags & 2) != 0,
                details);
        }

        [StructLayout(LayoutKind.Sequential)]
        private readonly unsafe struct ISOSGCHeapWalkVTable
        {
            public readonly delegate* unmanaged[Stdcall]<IntPtr, uint, char*, out uint, int> GetGCName;
            public readonly delegate* unmanaged[Stdcall]<IntPtr, SOSGCHeapInfo*, int> GetHeapInfo;
            public readonly delegate* unmanaged[Stdcall]<IntPtr, uint, SOSGCHeapRange*, out uint, int> GetHeapRanges;
            public readonly delegate* unmanaged[Stdcall]<IntPtr, ulong /*ClrDataAddress*/, ulong /*ClrDataAddress*/, uint, SOSGCHeapObject*, out uint, int> GetHeapRangeObjects;
            public readonly delegate* unmanaged[Stdcall]<IntPtr, ulong /*ClrDataAddress*/, SOSGCHeapRange*, int> GetHeapRange;
            public readonly delegate* unmanaged[Stdcall]<IntPtr, ulong /*ClrDataAddress*/, SOSGCHeapObject*, int> FindContainingObject;
            public readonly delegate* unmanaged[Stdcall]<IntPtr, uint, uint, SOSGCFinalizableObject*, out uint, int> GetFinalizableObjects;
            public readonly delegate* unmanaged[Stdcall]<IntPtr, SOSGCHeapOutOfMemoryInfoNative*, int> GetOutOfMemoryInfo;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SOSGCHeapInfo
    {
        // 0 = the CoreCLR GC, 1 = heap described only by ranges
        public uint HeapModel;
        public uint MaxGeneration;
        public uint HeapCount;
        public int StructuresValid;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SOSGCHeapRange
    {
        public ClrDataAddress Start;
        public ClrDataAddress End;
        // 0 = normal, 1 = large objects, 2 = pinned objects, 3 = non-GC (frozen) objects
        public uint Kind;
        // -1 when the objects of the range are not all of the same generation
        public int Generation;
        // 1 = some objects of the range may not be enumerable
        public uint Flags;
        public uint Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SOSGCHeapObject
    {
        public ClrDataAddress Address;
        // 0 when the heap could not be parsed at Address
        public ClrDataAddress MethodTable;
        public ulong Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SOSGCFinalizableObject
    {
        public ClrDataAddress Address;
        public ClrDataAddress RootAddress;
        public int Generation;
        public uint State;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal unsafe struct SOSGCHeapOutOfMemoryInfoNative
    {
        public fixed char Reason[128];
        public ulong RequestedSize;
        public ulong GCIndex;
        public uint Flags;
        public uint DetailCount;
        public fixed char DetailNames[8 * 64];
        public fixed ulong DetailValues[8];
    }

    internal sealed record SOSGCHeapOutOfMemoryData(
        string Reason,
        ulong RequestedSize,
        ulong GCIndex,
        bool IsLargeObject,
        bool IsPinnedObject,
        IReadOnlyList<SOSGCHeapOutOfMemoryDetail> Details);

    internal readonly record struct SOSGCHeapOutOfMemoryDetail(string Name, ulong Value);
}
