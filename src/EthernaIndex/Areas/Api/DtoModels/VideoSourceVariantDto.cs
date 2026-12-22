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

namespace Etherna.EthernaIndex.Areas.Api.DtoModels
{
    public class VideoSourceVariantDto(
        SwarmAddress path,
        string quality,
        string? codecs,
        long size)
    {
        // Properties.
        public SwarmAddress Path { get; private set; } = path;
        public string Quality { get; private set; } = quality;
        public string? Codecs { get; private set; } = codecs;
        public long Size { get; private set; } = size;
    }
}
