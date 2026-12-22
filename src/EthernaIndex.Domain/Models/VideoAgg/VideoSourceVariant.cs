// Copyright 2021-present Etherna SA
// This file is part of Etherna Index.
// 
// Etherna Index is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation,
// either version 3 of the License, or (at your option) any later version.
// 
// Etherna Index is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY;
// without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.
// See the GNU Affero General Public License for more details.
// 
// You should have received a copy of the GNU Affero General Public License along with Etherna Index.
// If not, see <https://www.gnu.org/licenses/>.

using Etherna.SwarmSdk.Models;
using System;

namespace Etherna.EthernaIndex.Domain.Models.VideoAgg
{
    /// <summary>
    /// A variant of an hls source, as the master playlist lists it in a manifest from v3.0
    /// </summary>
    public class VideoSourceVariant : ModelBase
    {
        // Constructors.
        public VideoSourceVariant(
            SwarmUri path,
            string quality,
            string? codecs,
            long size)
        {
            Codecs = codecs;
            Path = path;
            Quality = quality;
            Size = size;
        }
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
        protected VideoSourceVariant() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.

        // Properties.
        public virtual string? Codecs { get; set; }
        public virtual SwarmUri Path { get; set; }
        public virtual string Quality { get; set; }
        public virtual long Size { get; set; }

        // Methods.
        public override bool Equals(object? obj)
        {
            if (ReferenceEquals(this, obj)) return true;
            if (obj is not VideoSourceVariant other) return false;
            return GetType() == other.GetType() &&
                string.Equals(Codecs, other.Codecs, StringComparison.Ordinal) &&
                Path.Equals(other.Path) &&
                string.Equals(Quality, other.Quality, StringComparison.Ordinal) &&
                Size == other.Size;
        }

        public override int GetHashCode()
        {
            var hashCode = new HashCode();
            hashCode.Add(Codecs, StringComparer.Ordinal);
            hashCode.Add(Path);
            hashCode.Add(Quality, StringComparer.Ordinal);
            hashCode.Add(Size);
            return hashCode.ToHashCode();
        }
    }
}
