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

using Etherna.EthernaIndex.Domain.Models.VideoAgg;
using Etherna.SwarmSdk.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Etherna.EthernaIndex.Areas.Api.DtoModels
{
    public class VideoManifest2Dto
    {
        // Constructors.
        public VideoManifest2Dto(
            VideoManifest videoManifest)
        {
            ArgumentNullException.ThrowIfNull(videoManifest);

            Hash = videoManifest.ManifestReference;

            var metadata = videoManifest.Metadata;
            if (metadata is null)
            {
                Sources = [];
                return;
            }

            AspectRatio = metadata.AspectRatio;
            CreatedAt = metadata.CreatedAt;
            Description = metadata.Description;
            Duration = metadata.Duration;
            IsNsfw = metadata.IsNsfw;
            PersonalData = metadata.PersonalData;
            Sources = metadata.Sources
                .Select(s => new VideoSourceDto(
                    s.Type,
                    s.Quality,
                    s.Path.ToSwarmAddress(videoManifest.ManifestReference),
                    s.Size,
                    s.Variants.Select(v => new VideoSourceVariantDto(
                        v.Path.ToSwarmAddress(videoManifest.ManifestReference),
                        v.Quality,
                        v.Codecs,
                        v.Size)),
                    s.AudioRenditions.Select(r => new VideoSourceAudioRenditionDto(
                        r.Path.ToSwarmAddress(videoManifest.ManifestReference),
                        r.Size))));

            if (metadata.Thumbnail is not null)
                Thumbnail = new Image2Dto(
                    metadata.Thumbnail.AspectRatio,
                    metadata.Thumbnail.Blurhash,
                    metadata.Thumbnail.Sources.Select(s => new ImageSourceDto(
                        s.Type,
                        s.Path.ToSwarmAddress(videoManifest.ManifestReference),
                        s.Width)));

            Title = metadata.Title;
            UpdatedAt = metadata.UpdatedAt;
        }

        // Properties.
        public float AspectRatio { get; }
        public long CreatedAt { get; }
        public string? Description { get; }
        public long? Duration { get; }
        public SwarmReference Hash { get; }
        public bool IsNsfw { get; }
        public string? PersonalData { get; }
        public IEnumerable<VideoSourceDto> Sources { get; }
        public Image2Dto? Thumbnail { get; }
        public string? Title { get; }
        public long? UpdatedAt { get; }
    }
}
