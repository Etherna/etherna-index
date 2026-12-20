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

using Etherna.EthernaIndex.Domain;
using Etherna.EthernaIndex.Domain.Models;
using Etherna.EthernaIndex.Domain.Models.UserAgg;
using Etherna.EthernaIndex.Domain.Models.VideoAgg;
using Etherna.EthernaIndex.Services.Infrastructure;
using Etherna.Sdk.Tools.Video.Models;
using Etherna.SwarmSdk.Models;
using Hangfire;
using Hangfire.Common;
using Hangfire.Server;
using Hangfire.Storage;
using Microsoft.Extensions.Logging;
using Moq;
using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using ValidationError = Etherna.Sdk.Tools.Video.Models.ValidationError;
using Video = Etherna.EthernaIndex.Domain.Models.Video;
using VideoManifest = Etherna.EthernaIndex.Domain.Models.VideoAgg.VideoManifest;

namespace Etherna.EthernaIndex.Services.Tasks
{
    public class VideoManifestValidatorTaskTest
    {
        // Fields.
        private readonly PostageBatchId batchId = "db7fde96b8eb94c3ec43cf6547cf045b2a719a3d8b27489e08bb33c32afece4e";
        private readonly VideoManifestValidatorTask videoManifestValidatorTask;
        private readonly SwarmReference manifestReference = "1a345a1d73fd8f28d71e6b03d2e42f44721db94b734c2edcfe6fcd48b76a74f9";
        private readonly string videoId = "videoId";
        private readonly string address = "0x300a31dBAB42863F4b0bEa3E03d0aa89D47DB3f0";
        private readonly Mock<UserSharedInfo> userSharedInfoMock = new();
        private readonly Video video;
        private readonly VideoManifest videoManifest;
        private readonly Mock<IIndexDbContext> indexContext;
        private readonly Mock<ILogger<VideoManifestValidatorTask>> loggerMock;
        private readonly Mock<ISwarmService> swarmServiceMock;

        // Constructor.
        public VideoManifestValidatorTaskTest()
        {
            userSharedInfoMock.Setup(s => s.EtherAddress).Returns(address);
            var owner = new User(userSharedInfoMock.Object);
            video = new Video(owner, batchId);
            videoManifest = new VideoManifest(manifestReference);
            video.AddManifest(videoManifest);

            loggerMock = new Mock<ILogger<VideoManifestValidatorTask>>();
            swarmServiceMock = new Mock<ISwarmService>();

            // Mock Db Data.
            indexContext = new Mock<IIndexDbContext>();
            indexContext.Setup(_ => _.Videos.FindOneAsync(videoId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(video);

            // Inizialize.
            videoManifestValidatorTask = new VideoManifestValidatorTask(
                indexContext.Object,
                loggerMock.Object,
                swarmServiceMock.Object);
        }

        // Tests.
        [Fact]
        public async Task AppendManifestInVideoWhenIsValidAndHaveAnotherValidManifest()
        {
            // Arrange.
            //first manifest
            var firstManifest = new PublishedVideoManifest(
                manifestReference,
                Sdk.Tools.Video.Models.VideoManifest.BuildManifestV3(
                    1,
                    DateTimeOffset.Now,
                    "Description",
                    TimeSpan.FromSeconds(600),
                    false,
                    "Title",
                    EthAddress.Zero,
                    null,
                    [
                        new VideoManifestVideoSource("1080.mp4", VideoType.Mp4, "1080p", 32, [], [], [], SwarmReference.PlainZero),
                        new VideoManifestVideoSource("720.mp4", VideoType.Mp4, "720p", 32, [], [], [], SwarmReference.PlainZero)
                    ],
                    new VideoManifestImage(1, "", [new VideoManifestImageSource("thumb.jpg", ImageType.Jpeg, 100, SwarmReference.PlainZero)]),
                    []),
                []);
            swarmServiceMock
                .Setup(x => x.GetPublishedVideoManifestAsync(manifestReference, It.IsAny<CancellationToken>()))
                .ReturnsAsync(firstManifest);
            await videoManifestValidatorTask.RunAsync(videoId, manifestReference.ToString(), BuildPerformContext(0), TestContext.Current.CancellationToken);

            //second manifest for same video
            SwarmReference secondManifestReference = "2b678a1d73fd8f28d71e6b03d2e42f44721db94b734c2edcfe6fcd48b76a74f9";
            var secondManifest = new PublishedVideoManifest(
                manifestReference,
                Sdk.Tools.Video.Models.VideoManifest.BuildManifestV3(
                    1,
                    DateTimeOffset.Now,
                    "Description2",
                    TimeSpan.FromSeconds(600),
                    false,
                    "Title2",
                    EthAddress.Zero,
                    null,
                    [
                        new VideoManifestVideoSource("1080.mp4", VideoType.Mp4, "1080p", 98, [], [], [], SwarmReference.PlainZero)
                    ],
                    new VideoManifestImage(1, "", [new VideoManifestImageSource("thumb.jpg", ImageType.Jpeg, 100, SwarmReference.PlainZero)]),
                    []),
                []);
            var secondVideoManifest = new VideoManifest(secondManifestReference);
            
            video.AddManifest(secondVideoManifest);
            var secondIndexContext = new Mock<IIndexDbContext>();
            secondIndexContext.Setup(_ => _.Videos.FindOneAsync(videoId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(video);
            
            var secondSwarmService = new Mock<ISwarmService>();
            secondSwarmService
                .Setup(x => x.GetPublishedVideoManifestAsync(secondManifestReference, It.IsAny<CancellationToken>()))
                .ReturnsAsync(secondManifest);
            var secondMetadataVideoValidatorTask = new VideoManifestValidatorTask(
                secondIndexContext.Object,
                loggerMock.Object,
                secondSwarmService.Object);

            // Action.
            await secondMetadataVideoValidatorTask.RunAsync(videoId, secondManifestReference.ToString(), BuildPerformContext(0), TestContext.Current.CancellationToken);

            // Assert.
            Assert.True(secondVideoManifest.IsValid);
            Assert.NotNull(secondVideoManifest.ValidationTime);
            Assert.Equal(2, video.VideoManifests.Count());
            Assert.Contains(video.VideoManifests,
                i => i.ManifestReference == manifestReference);
            Assert.Contains(video.VideoManifests,
                i => i.ManifestReference == secondManifestReference);
            Assert.Equal(secondManifestReference, video.LastValidManifest!.ManifestReference);
        }

        [Fact]
        public async Task FailValidationWithInvalidMetadata()
        {
            // Arrange.
            swarmServiceMock.Setup(x => x.GetPublishedVideoManifestAsync(manifestReference, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new PublishedVideoManifest(manifestReference, null, [new ValidationError(ValidationErrorType.Unknown)]));
        
            // Action.
            await videoManifestValidatorTask.RunAsync(videoId, manifestReference.ToString(), BuildPerformContext(0), TestContext.Current.CancellationToken);
        
            // Assert.
            Assert.False(videoManifest.IsValid);
            Assert.NotNull(videoManifest.ValidationTime);
            Assert.Contains(video.VideoManifests, i => i.ManifestReference == manifestReference);
            Assert.Null(video.LastValidManifest);
        }

        [Fact]
        public async Task FailValidationWithUnsupportedManifestVersion()
        {
            // Arrange.
            var publishedVideoManifest = new PublishedVideoManifest(
                manifestReference,
                Sdk.Tools.Video.Models.VideoManifest.BuildManifestV3(
                    1,
                    DateTimeOffset.Now,
                    "Description",
                    TimeSpan.FromSeconds(600),
                    false,
                    "Title",
                    EthAddress.Zero,
                    null,
                    [
                        new VideoManifestVideoSource("720p.mp4", VideoType.Mp4, "720p", 32, [], [], [], SwarmReference.PlainZero)
                    ],
                    new VideoManifestImage(1, "", [new VideoManifestImageSource("thumb.jpg", ImageType.Jpeg, 100, SwarmReference.PlainZero)]),
                    []),
                [],
                new Version(1, 2));
            swarmServiceMock
                .Setup(x => x.GetPublishedVideoManifestAsync(manifestReference, It.IsAny<CancellationToken>()))
                .ReturnsAsync(publishedVideoManifest);

            // Action.
            await videoManifestValidatorTask.RunAsync(videoId, manifestReference.ToString(), BuildPerformContext(0), TestContext.Current.CancellationToken);

            // Assert.
            Assert.False(videoManifest.IsValid);
            Assert.NotNull(videoManifest.ValidationTime);
            Assert.Contains(videoManifest.ValidationErrors,
                i => i.ErrorType == ValidationErrorType.UnsupportedManifestVersion);
            Assert.Null(videoManifest.Metadata);
            Assert.Contains(video.VideoManifests,
                i => i.ManifestReference == manifestReference);
            Assert.Null(video.LastValidManifest);
        }

        [Fact]
        public async Task FailValidationWithWrongJson()
        {
            // Arrange.
            swarmServiceMock.Setup(x => x.GetPublishedVideoManifestAsync(manifestReference, It.IsAny<CancellationToken>()))
                .Returns(Task.FromResult(new PublishedVideoManifest(
                    manifestReference, null, [new(ValidationErrorType.JsonConvert, "Unable to parse json")])));

            // Action.
            await videoManifestValidatorTask.RunAsync(videoId, manifestReference.ToString(), BuildPerformContext(0), TestContext.Current.CancellationToken);

            // Assert.
            Assert.False(videoManifest.IsValid);
            Assert.NotNull(videoManifest.ValidationTime);
            Assert.Contains(videoManifest.ValidationErrors,
                i => i.ErrorMessage == "Unable to parse json" &&
                    i.ErrorType == ValidationErrorType.JsonConvert);
            Assert.Contains(video.VideoManifests,
                i => i.ManifestReference == manifestReference);
            Assert.Null(video.LastValidManifest);
        }

        [Fact]
        public async Task FailValidationWithUnreachableContentAtLastAttempt()
        {
            // Arrange.
            swarmServiceMock.Setup(x => x.GetPublishedVideoManifestAsync(manifestReference, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TimeoutException());

            // Action.
            await videoManifestValidatorTask.RunAsync(
                videoId,
                manifestReference.ToString(),
                BuildPerformContext(VideoManifestValidatorTask.MaxRetryAttempts),
                TestContext.Current.CancellationToken);

            // Assert.
            Assert.False(videoManifest.IsValid);
            Assert.NotNull(videoManifest.ValidationTime);
            Assert.Equal(ValidationErrorType.UnreachableContent, Assert.Single(videoManifest.ValidationErrors).ErrorType);
            Assert.Null(video.LastValidManifest);
            indexContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task InsertManifestInVideoWhenIsValid()
        {
            // Arrange.
            var publishedVideoManifest = new PublishedVideoManifest(
                manifestReference,
                Sdk.Tools.Video.Models.VideoManifest.BuildManifestV3(
                    1,
                    DateTimeOffset.Now,
                    "Description",
                    TimeSpan.FromSeconds(600),
                    false,
                    "Title",
                    EthAddress.Zero,
                    null,
                    [
                        new VideoManifestVideoSource("720.mp4", VideoType.Mp4, "720p", 32, [], [], [], SwarmReference.PlainZero)
                    ],
                    new VideoManifestImage(1, "", [new VideoManifestImageSource("thumb.jpg", ImageType.Jpeg, 100, SwarmReference.PlainZero)]),
                    []),
                [],
                new Version(2, 1));
            swarmServiceMock
                .Setup(x => x.GetPublishedVideoManifestAsync(manifestReference, It.IsAny<CancellationToken>()))
                .ReturnsAsync(publishedVideoManifest);

            // Action.
            await videoManifestValidatorTask.RunAsync(videoId, manifestReference.ToString(), BuildPerformContext(0), TestContext.Current.CancellationToken);

            // Assert.
            Assert.True(videoManifest.IsValid);
            Assert.NotNull(videoManifest.ValidationTime);
            Assert.Equal(publishedVideoManifest.Manifest!.Title, videoManifest.Metadata!.Title);
            Assert.Empty(videoManifest.ValidationErrors);
            Assert.Contains(video.VideoManifests,
                i => i.ManifestReference == manifestReference);
            Assert.Equal(manifestReference, video.LastValidManifest!.ManifestReference);
        }

        [Fact]
        public async Task KeepOutcomeOfValidatedManifestWithUnreachableContentAtLastAttempt()
        {
            // Arrange.
            video.SucceededManifestValidation(
                videoManifest,
                new VideoManifestMetadata("Title", "Description", 600, [new VideoSource("720.mp4", "720p", 32, "mp4")], null, 1, 1, null, null));
            swarmServiceMock.Setup(x => x.GetPublishedVideoManifestAsync(manifestReference, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TimeoutException());

            // Action.
            await Assert.ThrowsAsync<TimeoutException>(() => videoManifestValidatorTask.RunAsync(
                videoId,
                manifestReference.ToString(),
                BuildPerformContext(VideoManifestValidatorTask.MaxRetryAttempts),
                TestContext.Current.CancellationToken));

            // Assert.
            Assert.True(videoManifest.IsValid);
            Assert.NotNull(videoManifest.Metadata);
            Assert.Equal(videoManifest, video.LastValidManifest);
        }

        [Fact]
        public async Task LeaveManifestPendingWhenCanceledAtLastAttempt()
        {
            // Arrange.
            using var cancellationTokenSource = new CancellationTokenSource();
            await cancellationTokenSource.CancelAsync();
            swarmServiceMock.Setup(x => x.GetPublishedVideoManifestAsync(manifestReference, cancellationTokenSource.Token))
                .ThrowsAsync(new OperationCanceledException(cancellationTokenSource.Token));

            // Action.
            await Assert.ThrowsAsync<OperationCanceledException>(() => videoManifestValidatorTask.RunAsync(
                videoId,
                manifestReference.ToString(),
                BuildPerformContext(VideoManifestValidatorTask.MaxRetryAttempts),
                cancellationTokenSource.Token));

            // Assert.
            Assert.Null(videoManifest.IsValid);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(VideoManifestValidatorTask.MaxRetryAttempts - 1)]
        public async Task LeaveManifestPendingWithUnreachableContentBeforeLastAttempt(int retryCount)
        {
            // Arrange.
            swarmServiceMock.Setup(x => x.GetPublishedVideoManifestAsync(manifestReference, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TimeoutException());

            // Action.
            await Assert.ThrowsAsync<TimeoutException>(() => videoManifestValidatorTask.RunAsync(
                videoId,
                manifestReference.ToString(),
                BuildPerformContext(retryCount),
                TestContext.Current.CancellationToken));

            // Assert.
            Assert.Null(videoManifest.IsValid);
        }

        [Fact]
        public async Task ThrowWhenManifestIsNotOwnedByVideo()
        {
            // Arrange.
            SwarmReference notOwnedManifestReference = "3c789b1d73fd8f28d71e6b03d2e42f44721db94b734c2edcfe6fcd48b76a74f9";
            var publishedVideoManifest = new PublishedVideoManifest(
                notOwnedManifestReference,
                Sdk.Tools.Video.Models.VideoManifest.BuildManifestV3(
                    1,
                    DateTimeOffset.Now,
                    "Description",
                    TimeSpan.FromSeconds(600),
                    false,
                    "Title",
                    EthAddress.Zero,
                    null,
                    [
                        new VideoManifestVideoSource("720.mp4", VideoType.Mp4, "720p", 32, [], [], [], SwarmReference.PlainZero)
                    ],
                    new VideoManifestImage(1, "", [new VideoManifestImageSource("thumb.jpg", ImageType.Jpeg, 100, SwarmReference.PlainZero)]),
                    []),
                [],
                new Version(2, 1));
            swarmServiceMock
                .Setup(x => x.GetPublishedVideoManifestAsync(notOwnedManifestReference, It.IsAny<CancellationToken>()))
                .ReturnsAsync(publishedVideoManifest);

            // Action.
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                videoManifestValidatorTask.RunAsync(videoId, notOwnedManifestReference.ToString(), BuildPerformContext(0), TestContext.Current.CancellationToken));

            // Assert.
            Assert.Contains("doesn't own any manifest", exception.Message, StringComparison.Ordinal);
            Assert.Null(videoManifest.IsValid);
        }

        // Helpers.
        private static PerformContext BuildPerformContext(int retryCount)
        {
            //as Hangfire stores it: the parameter is missing until the first retry
            var connectionMock = new Mock<IStorageConnection>();
            connectionMock.Setup(c => c.GetJobParameter("jobId", "RetryCount"))
                .Returns(retryCount == 0 ? null! : retryCount.ToString(CultureInfo.InvariantCulture));

            return new PerformContext(
                new Mock<JobStorage>().Object,
                connectionMock.Object,
                new BackgroundJob("jobId", Job.FromExpression(() => Console.WriteLine()), DateTime.UtcNow),
                new JobCancellationToken(false));
        }
    }
}
