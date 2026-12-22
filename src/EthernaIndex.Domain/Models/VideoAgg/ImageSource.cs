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
using System.Collections.Generic;

namespace Etherna.EthernaIndex.Domain.Models.VideoAgg
{
    public class ImageSource : ModelBase
    {
        // Constructors.
        public ImageSource(
            int width,
            SwarmUri path,
            string? type)
        {
            Width = width;
            Type = type;
            Path = path;
        }
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
        protected ImageSource() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.

        // Properties.
        //relative to the root of the manifest, or the reference of the content itself in the manifests before v2.0
        public virtual SwarmUri Path { get; set; }

        //null where the manifest declares none, as the ones before v2.0
        public virtual string? Type { get; set; }

        public virtual int Width { get; set; }

        // Methods.
        public override bool Equals(object? obj)
        {
            if (ReferenceEquals(this, obj)) return true;
            if (obj is null) return false;
            return GetType() == obj.GetType() &&
                EqualityComparer<int?>.Default.Equals(Width, (obj as ImageSource)!.Width) &&
                EqualityComparer<string>.Default.Equals(Type, (obj as ImageSource)!.Type) &&
                EqualityComparer<SwarmUri>.Default.Equals(Path, (obj as ImageSource)!.Path);
        }

        public override int GetHashCode()
        {
            var hashCode = new HashCode();
            hashCode.Add(Path);
            hashCode.Add(Type, StringComparer.Ordinal);
            hashCode.Add(Width);
            return hashCode.ToHashCode();
        }
    }
}