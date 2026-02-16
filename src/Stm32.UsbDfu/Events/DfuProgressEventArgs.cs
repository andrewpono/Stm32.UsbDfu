using System;


namespace Anp.Stm32.UsbDfu.Events
{
    /// <summary>
    /// Progress event arguments suitable for both determinate and indeterminate progress.
    /// Generic and reusable: reports value/maximum, optional units, and optional phase/message.
    /// ProgressChangedEventArgs name is taken.
    /// </summary>
    public sealed class DfuProgressEventArgs : EventArgs
    {
        /// <summary>
        /// Human-readable stage name (e.g. "Erasing", "Writing", "Verifying").
        /// Optional; empty string if not provided.
        /// </summary>
        public string Stage { get; }

        /// <summary>
        /// Human-readable status message (e.g. "128 of 1024 bytes written").
        /// Optional; empty string if not provided.
        /// </summary>
        public string Message { get; }

        /// <summary>
        /// Progress value. Interpretation depends on <see cref="Units"/> (bytes, blocks, pages, etc.).
        /// </summary>
        public long Value { get; }

        /// <summary>
        /// Progress maximum (total). If null or &lt;= 0, progress is considered indeterminate.
        /// </summary>
        public long? Maximum { get; }

        /// <summary>
        /// Optional unit label for <see cref="Value"/> and <see cref="Maximum"/> (e.g. "bytes", "blocks").
        /// Empty string if not provided.
        /// </summary>
        public string Units { get; }

        /// <summary>
        /// Optional user tag/state object for correlation (operation id, UI handle, etc.).
        /// </summary>
        public object Tag { get; }

        /// <summary>
        /// Timestamp when the progress snapshot was created.
        /// Useful for rate/ETA calculations outside the library.
        /// </summary>
        public DateTime TimestampUtc { get; }

        /// <summary>
        /// True when progress cannot be determined (no usable maximum provided).
        /// </summary>
        public bool IsIndeterminate => !Maximum.HasValue || Maximum.Value <= 0;

        /// <summary>
        /// Fraction complete in range [0..1], or null if indeterminate.
        /// </summary>
        public double? Fraction
        {
            get
            {
                if (IsIndeterminate)
                    return null;

                // Clamp to [0..1] for sanity even if callers send out-of-range values.
                double max = Maximum.Value;
                if (max <= 0)
                    return null;

                double f = Value / max;
                if (f < 0d) return 0d;
                if (f > 1d) return 1d;
                return f;
            }
        }

        /// <summary>
        /// Percentage complete in range [0..100], or null if indeterminate.
        /// </summary>
        public int? Percentage
        {
            get
            {
                var f = Fraction;
                if (!f.HasValue)
                    return null;

                // Use floor-style behavior (monotonic, reaches 100 only when done).
                int p = (int)(f.Value * 100d);

                if (p < 0) return 0;
                if (p > 100) return 100;
                return p;
            }
        }

        /// <summary>
        /// Creates determinate progress.
        /// </summary>
        public DfuProgressEventArgs(
            long value,
            long maximum,
            string message = null,
            string stage = null,
            string units = null,
            object tag = null)
            : this(value, (long?)maximum, message, stage, units, tag)
        {
        }

        /// <summary>
        /// Creates determinate or indeterminate progress (if maximum is null or &lt;= 0).
        /// </summary>
        public DfuProgressEventArgs(
            long value,
            long? maximum,
            string message = null,
            string stage = null,
            string units = null,
            object tag = null)
        {
            Value = value;
            Maximum = maximum;
            Message = message ?? string.Empty;
            Stage = stage ?? string.Empty;
            Units = units ?? string.Empty;
            Tag = tag;
            TimestampUtc = DateTime.UtcNow;
        }

        /// <summary>
        /// Convenience factory for indeterminate progress updates.
        /// </summary>
        public static DfuProgressEventArgs Indeterminate(string message, string stage = null, object tag = null)
            => new DfuProgressEventArgs(0, null, message, stage, null, tag);

        /// <summary>
        /// Get string representation.
        /// </summary>
        /// <returns>String representation</returns>
        public override string ToString()
        {
            // Helpful for debugging/logging without being overly verbose.
            if (IsIndeterminate)
                return string.IsNullOrEmpty(Stage) ? Message : (Stage + ": " + Message);

            if (string.IsNullOrEmpty(Units))
                return $"{Value}/{Maximum} ({Percentage}%) - {Stage} {Message}".Trim();

            return $"{Value}/{Maximum} {Units} ({Percentage}%) - {Stage} {Message}".Trim();
        }
    }
}

