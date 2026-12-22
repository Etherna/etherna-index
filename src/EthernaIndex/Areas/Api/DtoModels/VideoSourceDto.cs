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
using System.Collections.Generic;

namespace Etherna.EthernaIndex.Areas.Api.DtoModels
{
    public class VideoSourceDto(
        string type,
        string? quality,
        SwarmAddress path,
        long size,
        IEnumerable<VideoSourceVariantDto> variants,
        IEnumerable<VideoSourceAudioRenditionDto> audioRenditions)
    {
        // Properties.
        public string Type { get; private set; } = type;
        public string? Quality { get; private set; } = quality;
        public SwarmAddress Path { get; private set; } = path;
        public long Size { get; private set; } = size;

        //of the hls source of a manifest from v3.0, as its master playlist lists them: empty for any other source
        public IEnumerable<VideoSourceVariantDto> Variants { get; private set; } = variants;
        public IEnumerable<VideoSourceAudioRenditionDto> AudioRenditions { get; private set; } = audioRenditions;
    }
}
