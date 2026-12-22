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
using Etherna.EthernaIndex.ElasticSearch.Documents;
using Etherna.SwarmSdk.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Etherna.EthernaIndex.Areas.Api.DtoModels
{
    [Obsolete("Used only for API backwards compatibility")]
    public class VideoManifestDto
    {
        // Constructors.
        public VideoManifestDto(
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

            Description = metadata.Description;
            Duration = metadata.Duration;
            PersonalData = metadata.PersonalData;
            Sources = metadata.Sources
                .Select(s => new SourceDto(
                    s.Bitrate,
                    s.Quality ?? "",
                    s.Path.ToSwarmAddress(videoManifest.ManifestReference),
                    s.Size));

            //this dto has one address for each width: the first, where the thumbnail comes in more formats at a width
            if (metadata.Thumbnail is not null)
                Thumbnail = new ImageDto(
                    metadata.Thumbnail.AspectRatio,
                    metadata.Thumbnail.Blurhash,
                    metadata.Thumbnail.Sources
                        .GroupBy(s => s.Width)
                        .ToDictionary(
                            g => $"{g.Key}w",
                            g => g.First().Path.ToSwarmAddress(videoManifest.ManifestReference)));

            Title = metadata.Title;
        }

        public VideoManifestDto(
            VideoDocument videoDocument)
        {
            ArgumentNullException.ThrowIfNull(videoDocument);

            Description = videoDocument.Description;
            Duration = videoDocument.Duration;
            Hash = videoDocument.ManifestReference;
            PersonalData = null;
            OriginalQuality = null;
            Sources = [];

            //this dto has one address for each width: the first, where the thumbnail comes in more formats at a width
            if (videoDocument.Thumbnail is not null)
                Thumbnail = new ImageDto(
                    videoDocument.Thumbnail.AspectRatio,
                    videoDocument.Thumbnail.Blurhash,
                    videoDocument.Thumbnail.Sources
                        .GroupBy(s => s.Width)
                        .ToDictionary(
                            g => $"{g.Key}w",
                            g => SwarmAddress.FromString(g.First().Path)));

            Title = videoDocument.Title;
        }

        // Properties.
        public string? Description { get; }
        public long? Duration { get; }
        public SwarmReference Hash { get; }
        public string? OriginalQuality { get; }
        public string? PersonalData { get; }
        public IEnumerable<SourceDto> Sources { get; }
        public ImageDto? Thumbnail { get; }
        public string? Title { get; }
    }
}
