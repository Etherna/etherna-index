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
using Moq;
using Xunit;

namespace Etherna.EthernaIndex.Areas.Api.DtoModels
{
#pragma warning disable CS0618 // Type or member is obsolete: the dto of the deprecated routes is what is tested here
    public class VideoManifestDtoTest
    {
        // Fields.
        private readonly SwarmReference manifestReference = "af4b8b977a36938bfbc62ed2f9014883e3ae651e3698b16366bd29a5ad228863";

        // Tests.
        [Fact]
        public void GiveOneThumbnailAddressForEachWidthOfManifest()
        {
            // Arrange.
            //a thumbnail published in two formats at the same width
            var videoManifestMock = new Mock<VideoManifest>(manifestReference) { CallBase = true };
            videoManifestMock.Setup(m => m.Metadata).Returns(new VideoManifestMetadata(
                "Title",
                "Description",
                420,
                [],
                new Thumbnail(1.77f, "LEHV6nWB2yk8pyo0adR*.7kCMdnj",
                [
                    new ImageSource(480, "thumb/480.avif", "Avif"),
                    new ImageSource(480, "thumb/480.jpeg", "Jpeg"),
                    new ImageSource(960, "thumb/960.avif", "Avif")
                ]),
                1.77f,
                123456,
                null,
                null,
                false));

            // Action.
            var manifestDto = new VideoManifestDto(videoManifestMock.Object);

            // Assert.
            Assert.Equal(2, manifestDto.Thumbnail!.Sources.Count);
            Assert.Equal($"{manifestReference}/thumb/480.avif", manifestDto.Thumbnail.Sources["480w"].ToString());
            Assert.Equal($"{manifestReference}/thumb/960.avif", manifestDto.Thumbnail.Sources["960w"].ToString());
        }

        [Fact]
        public void GiveOneThumbnailAddressForEachWidthOfSearchDocument()
        {
            // Arrange.
            //a thumbnail published in two formats at the same width
            var videoDocument = new VideoDocument
            {
                Description = "Description",
                ManifestReference = manifestReference.ToString(),
                Thumbnail = new ImageDocument(1.77f, "LEHV6nWB2yk8pyo0adR*.7kCMdnj",
                [
                    new SourceImageDocument(480, $"{manifestReference}/thumb/480.avif", "Avif"),
                    new SourceImageDocument(480, $"{manifestReference}/thumb/480.jpeg", "Jpeg"),
                    new SourceImageDocument(960, $"{manifestReference}/thumb/960.avif", "Avif")
                ]),
                Title = "Title"
            };

            // Action.
            var manifestDto = new VideoManifestDto(videoDocument);

            // Assert.
            Assert.Equal(2, manifestDto.Thumbnail!.Sources.Count);
            Assert.Equal($"{manifestReference}/thumb/480.avif", manifestDto.Thumbnail.Sources["480w"].ToString());
            Assert.Equal($"{manifestReference}/thumb/960.avif", manifestDto.Thumbnail.Sources["960w"].ToString());
        }
    }
#pragma warning restore CS0618
}
