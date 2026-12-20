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

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Etherna.EthernaIndex.Domain.Models.VideoAgg
{
    public class Thumbnail : ModelBase
    {
        // Fields.
        private List<ImageSource> _sources = [];

        // Constructors.
        public Thumbnail(
            float aspectRatio,
            string blurhash,
            IEnumerable<ImageSource> sources)
        {
            AspectRatio = aspectRatio;
            Blurhash = blurhash;
            _sources.AddRange(sources!);
        }
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
        protected Thumbnail() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.

        // Properties.
        public virtual float AspectRatio { get; set; }
        public virtual string Blurhash { get; set; }
        public virtual IEnumerable<ImageSource> Sources
        {
            get => _sources;
            protected set => _sources = [..value ?? []];
        }

        // Methods.
        [SuppressMessage("Maintainability", "CA1508:Avoid dead conditional code")]
        public override bool Equals(object? obj)
        {
            if (ReferenceEquals(this, obj)) return true;
            if (obj is null) return false;
            return GetType() == obj.GetType() &&
                AspectRatio.Equals((obj as Thumbnail)?.AspectRatio) &&
                EqualityComparer<string>.Default.Equals(Blurhash, (obj as Thumbnail)!.Blurhash) &&
                Sources.Count() == (obj as Thumbnail)?.Sources?.Count() && !Sources.Except(((Thumbnail)obj).Sources).Any();
        }

        public override int GetHashCode() =>
            AspectRatio.GetHashCode() ^
            Blurhash.GetHashCode(StringComparison.Ordinal) ^
            Sources.GetHashCode();
    }
}
