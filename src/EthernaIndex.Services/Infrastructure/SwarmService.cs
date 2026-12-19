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

#if DEBUG_MOCKUP_SWARM
using Etherna.Sdk.Tools.Video.Models;
using Etherna.SwarmSdk.Models;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.EthernaIndex.Services.Infrastructure
{
    public class SwarmService : ISwarmService
    {
        // Fields.
        private readonly Dictionary<SwarmReference, object> SwarmObjectMockups = new(); //reference->object
        
        // Methods.
        public Task<PublishedVideoManifest> GetPublishedVideoManifestAsync(
            SwarmReference manifestReference,
            CancellationToken cancellationToken = default) =>
            Task.FromResult((PublishedVideoManifest)SwarmObjectMockups[manifestReference]);

        public void SetupReferenceMockup(SwarmReference reference, object returnedObject) =>
            SwarmObjectMockups[reference] = returnedObject;

        public PublishedVideoManifest SetupNewPublishedVideoManifestMockup(SwarmReference manifestReference)
        {
            var manifest = new PublishedVideoManifest(
                manifestReference,
                VideoManifest.BuildManifestV3(
                    1.77f,
                    DateTimeOffset.UtcNow,
                    "Test description",
                    TimeSpan.FromMinutes(10),
                    false,
                    "Mocked sample video",
                    EthAddress.Zero,
                    """{"test":"sample"}""",
                    [new VideoManifestVideoSource("sources/playlist.m3u8", VideoType.Hls, null, 100000000, [new VideoManifestVideoSourceVariant("720p/playlist.m3u8", "720p", null, 100000000)], [], [], SwarmReference.PlainZero)],
                    new VideoManifestImage(1.77f, "LEHV6nWB2yk8pyo0adR*.7kCMdnj", [new VideoManifestImageSource("myThumb.jpg", ImageType.Jpeg, 480, SwarmReference.PlainZero)]),
                    []
                ),
                []);

            SetupReferenceMockup(manifestReference, manifest);

            return manifest;
        }
    }
}
#else
using Etherna.Sdk.Tools.UniversalFiles;
using Etherna.Sdk.Tools.Video.Models;
using Etherna.Sdk.Tools.Video.Services;
using Etherna.SwarmSdk.Models;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.EthernaIndex.Services.Infrastructure
{
    public class SwarmService(
        IUFileProvider uFileProvider,
        IVideoManifestService videoManifestService)
        : ISwarmService
    {
        // Methods.
        // Read the manifest files whole from the gateway's bzz endpoint, through the file provider. The entries are
        // reached at their path in the manifest, without resolving their references.
        public Task<PublishedVideoManifest> GetPublishedVideoManifestAsync(
            SwarmReference manifestReference,
            CancellationToken cancellationToken = default) =>
            videoManifestService.GetPublishedVideoManifestAsync(
                manifestReference,
                uFileProvider,
                cancellationToken);
    }
}
#endif
