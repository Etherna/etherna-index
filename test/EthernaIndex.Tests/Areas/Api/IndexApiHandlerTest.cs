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

using Etherna.Authentication;
using Etherna.EthernaIndex.Domain;
using Etherna.EthernaIndex.Domain.Models;
using Etherna.EthernaIndex.Domain.Models.VideoAgg;
using Etherna.EthernaIndex.ElasticSearch;
using Etherna.EthernaIndex.Services.Domain;
using Etherna.SwarmSdk.Models;
using Hangfire;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.EthernaIndex.Areas.Api
{
    public class IndexApiHandlerTest
    {
        // Fields.
        private readonly IndexApiHandler handler;
        private readonly Mock<IIndexDbContext> indexDbContextMock = new();

        // Constructor.
        public IndexApiHandlerTest()
        {
            handler = new IndexApiHandler(
                Mock.Of<IAuthorizationService>(),
                Mock.Of<IBackgroundJobClient>(),
                indexDbContextMock.Object,
                Mock.Of<IElasticSearchService>(),
                Mock.Of<IEthernaOpenIdConnectClient>(),
                Mock.Of<IHttpContextAccessor>(),
                NullLogger<IndexApiHandler>.Instance,
                Mock.Of<ISharedDbContext>(),
                Mock.Of<IUserService>(),
                Mock.Of<IVideoService>());
        }

        // Tests.
        [Fact]
        public async Task ReportVideoAsync_WhenReferenceIsNotOfTheVideo()
        {
            // Arrange.
            SwarmReference manifestReference = "af4b8b977a36938bfbc62ed2f9014883e3ae651e3698b16366bd29a5ad228863";
            SwarmReference otherReference = "2b678d2d2b8cbd0d9d1bb1a6a8c1b2a4f5e6d7c8b9a0f1e2d3c4b5a697887766";

            var videoMock = new Mock<Video>();
            videoMock.Setup(v => v.VideoManifests).Returns([new VideoManifest(manifestReference)]);
            indexDbContextMock.Setup(c => c.Videos.FindOneAsync("videoId", It.IsAny<CancellationToken>()))
                .ReturnsAsync(videoMock.Object);

            // Action.
            var result = await handler.ReportVideoAsync("videoId", otherReference, "description");

            // Assert.
            Assert.Equal(StatusCodes.Status404NotFound, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
        }
    }
}
