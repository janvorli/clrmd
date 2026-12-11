// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Diagnostics.Runtime.AbstractDac;
using Microsoft.Diagnostics.Runtime.DacImplementation;
using Xunit;

namespace Microsoft.Diagnostics.Runtime.Tests
{
    public class DacHeapTests
    {
        [Theory]
        [InlineData(ClrFlavor.Desktop, 8, 0)]
        [InlineData(ClrFlavor.Core, 0, 2)]
        [InlineData(ClrFlavor.Core, 7, 0)]
        [InlineData(ClrFlavor.Core, 8, 2)]
        [InlineData(ClrFlavor.Core, 9, 1)]
        public void GetThinLockLayoutSelectsRuntimeLayout(ClrFlavor flavor, int majorVersion, int expected)
        {
            Assert.Equal(expected, (int)DacHeap.GetThinLockLayout(flavor, new Version(majorVersion, 0)));
        }

        [Theory]
        [InlineData(false, 0x00001401u, 1u, 5u)]
        [InlineData(true, 0x00050001u, 1u, 5u)]
        [InlineData(false, 0x000017FFu, 1023u, 5u)]
        [InlineData(true, 0x0005FFFFu, 65535u, 5u)]
        public void GetThinlockDataDecodesRuntimeLayout(bool useLargeThreadIdLayout, uint header, uint expectedThreadId, uint expectedRecursion)
        {
            (uint threadId, uint recursion) = DacHeap.GetThinlockData(header, useLargeThreadIdLayout);

            Assert.Equal(expectedThreadId, threadId);
            Assert.Equal(expectedRecursion, recursion);
        }

        [Theory]
        [InlineData(false, 0x00001401u, true)]
        [InlineData(true, 0x00050001u, true)]
        [InlineData(false, 0x00001400u, false)]
        [InlineData(true, 0x00050000u, false)]
        [InlineData(false, 0x08000001u, false)]
        [InlineData(true, 0x08000001u, false)]
        [InlineData(false, 0x10000001u, false)]
        [InlineData(true, 0x10000001u, false)]
        public void HasThinlockUsesRuntimeLayout(bool useLargeThreadIdLayout, uint header, bool expected)
        {
            Assert.Equal(expected, DacHeap.HasThinlock(header, useLargeThreadIdLayout));
        }

        [Fact]
        public void CreateSubHeapInfoMapsHeapRangesToSegments()
        {
            FakeGCHeapWalker walker = new(
                new GCHeapRangeInfo { Start = 0x5000, End = 0x6000, Kind = GCHeapRangeKind.Normal, Generation = 2, IsPartial = true },
                new GCHeapRangeInfo { Start = 0x1000, End = 0x2000, Kind = GCHeapRangeKind.Normal, Generation = 0 },
                new GCHeapRangeInfo { Start = 0x3000, End = 0x3000, Kind = GCHeapRangeKind.Normal, Generation = 1 },
                new GCHeapRangeInfo { Start = 0x2000, End = 0x3000, Kind = GCHeapRangeKind.Normal, Generation = 1 },
                new GCHeapRangeInfo { Start = 0x7000, End = 0x8000, Kind = GCHeapRangeKind.Normal, Generation = -1 },
                new GCHeapRangeInfo { Start = 0x9000, End = 0xA000, Kind = GCHeapRangeKind.Large, Generation = 2 },
                new GCHeapRangeInfo { Start = 0xB000, End = 0xC000, Kind = GCHeapRangeKind.Pinned, Generation = 2 },
                new GCHeapRangeInfo { Start = 0xD000, End = 0xE000, Kind = GCHeapRangeKind.NonGC, Generation = 2 });

            SubHeapInfo subHeap = DacHeap.CreateSubHeapInfo(walker);

            // Empty ranges are dropped and segments are sorted by address.
            Assert.Equal(
                new[]
                {
                    (0x1000ul, 0x2000ul, GCSegmentKind.Generation0),
                    (0x2000ul, 0x3000ul, GCSegmentKind.Generation1),
                    (0x5000ul, 0x6000ul, GCSegmentKind.Generation2),
                    (0x7000ul, 0x8000ul, GCSegmentKind.Generation2),
                    (0x9000ul, 0xA000ul, GCSegmentKind.Large),
                    (0xB000ul, 0xC000ul, GCSegmentKind.Pinned),
                    (0xD000ul, 0xE000ul, GCSegmentKind.Frozen),
                },
                subHeap.Segments.Select(s => (s.ObjectRange.Start, s.ObjectRange.End, s.Kind)));

            Assert.Equal(0x5000ul, Assert.Single(subHeap.Segments, s => s.IsPartial).Address);
            Assert.All(subHeap.Segments, s =>
            {
                Assert.Equal(0ul, s.CommittedMemory.Length);
                Assert.Equal(0ul, s.ReservedMemory.Length);
            });
            // ClrSubHeap requires the regions layout of the finalization fill pointers; the queues are empty.
            Assert.Equal(7, subHeap.FinalizationPointers.Length);
            Assert.All(subHeap.FinalizationPointers, p => Assert.Equal(0ul, p));
        }

        private sealed class FakeGCHeapWalker : IAbstractGCHeapWalker
        {
            private readonly GCHeapRangeInfo[] _ranges;

            public FakeGCHeapWalker(params GCHeapRangeInfo[] ranges) => _ranges = ranges;

            public string GCName => "fake";

            public IEnumerable<GCHeapRangeInfo> EnumerateHeapRanges() => _ranges;

            public IEnumerable<GCHeapObjectInfo> EnumerateObjects(ulong rangeStart) => throw new NotSupportedException();

            public bool TryFindContainingObject(ulong address, out GCHeapObjectInfo obj) => throw new NotSupportedException();
        }
    }
}
