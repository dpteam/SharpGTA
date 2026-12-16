using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace SharpGTA.Assets
{
    public sealed class IfpScanFailure
    {
        internal IfpScanFailure(string name, string message)
        {
            Name = name;
            Message = message;
        }

        public string Name { get; private set; }
        public string Message { get; private set; }
    }

    /// <summary>
    /// Aggregate of one pass over every IFP entry in the loaded images. Counts are the same
    /// numbers `IFP:` prints for a single loose package, so a scan of `ANIM/cuts.img` can be
    /// compared with the loose `ANIM/ped.ifp` probe.
    /// </summary>
    public sealed class IfpScanReport
    {
        private readonly List<IfpScanFailure> failures = new List<IfpScanFailure>();
        private readonly ReadOnlyCollection<IfpScanFailure> readOnlyFailures;

        public IfpScanReport()
        {
            readOnlyFailures = failures.AsReadOnly();
        }

        public int FileCount { get; internal set; }
        public int FailedFileCount { get; internal set; }
        public int EmptyFileCount { get; internal set; }

        /// <summary>Number of `ANPK` packages across all successfully read files.</summary>
        public int BlockCount { get; internal set; }

        public int AnimationCount { get; internal set; }
        public int SequenceCount { get; internal set; }
        public int FrameCount { get; internal set; }

        /// <summary>`IFP:` prints `longest` with three decimals; this keeps the raw seconds.</summary>
        public float LongestDuration { get; internal set; }

        public ReadOnlyCollection<IfpScanFailure> Failures { get { return readOnlyFailures; } }

        internal void AddFailure(string name, string message)
        {
            FailedFileCount++;
            if (failures.Count < 32)
                failures.Add(new IfpScanFailure(name, message));
        }
    }
}