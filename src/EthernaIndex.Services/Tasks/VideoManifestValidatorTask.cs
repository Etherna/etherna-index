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
using Etherna.EthernaIndex.Domain.Models.VideoAgg;
using Etherna.EthernaIndex.Services.Extensions;
using Etherna.EthernaIndex.Services.Infrastructure;
using Etherna.Sdk.Tools.Video.Models;
using Hangfire.Server;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using ValidationError = Etherna.EthernaIndex.Domain.Models.VideoAgg.ValidationError;

namespace Etherna.EthernaIndex.Services.Tasks
{
    public class VideoManifestValidatorTask(
        IIndexDbContext indexDbContext,
        ILogger<VideoManifestValidatorTask> logger,
        ISwarmService swarmService)
        : IVideoManifestValidatorTask
    {
        // Consts.
        public const int MaxRetryAttempts = 10;
        private const string RetryCountJobParameter = "RetryCount"; //written by Hangfire's AutomaticRetryAttribute

        // Methods.
        public async Task RunAsync(
            string videoId,
            string manifestReference,
            PerformContext performContext,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(performContext);

            logger.VideoManifestValidationStarted(videoId, manifestReference);

            VideoManifestMetadata videoMetadata;
            var validationErrors = new List<ValidationError>();

            // Get published video manifest.
            /* Fetch it from swarm before reading models from db: the fetch can be slow, and the models
             * read after it are the freshest when the validation outcome is saved. */
#if DEBUG_MOCKUP_SWARM
            swarmService.SetupNewPublishedVideoManifestMockup(manifestReference);
#endif
            PublishedVideoManifest publishedVideoManifest;
            Exception? retrievalException = null;
            try
            {
                publishedVideoManifest = await swarmService.GetPublishedVideoManifestAsync(manifestReference, cancellationToken);
            }
            catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                //the content could still be propagating, or the gateway be down: the automatic retry schedules the next attempt
                if (performContext.GetJobParameter<int>(RetryCountJobParameter) < MaxRetryAttempts)
                    throw;

                // Give up: without an outcome the manifest would stay pending forever.
                publishedVideoManifest = new PublishedVideoManifest(
                    manifestReference,
                    null,
                    [new(ValidationErrorType.UnreachableContent, "Manifest content can't be retrieved from Swarm")]);
                retrievalException = e;
            }

            // Get video with manifest.
            var video = await indexDbContext.Videos.FindOneAsync(videoId, cancellationToken);

            // The list items are id only summaries: preload what the lookup and the validation outcome read.
            await indexDbContext.LoadValuesAsync(
                video.VideoManifests,
                m => m.CreationDateTime,
                m => m.IsValid,
                m => m.ManifestReference);

            /* Resolve the manifest from the video's own manifest list, where documents are loaded by id.
             * A global query by reference could resolve a different document with the same reference,
             * not owned by this video. */
            var videoManifest = video.VideoManifests.FirstOrDefault(m => m.ManifestReference == manifestReference) ??
                throw new InvalidOperationException($"Video {videoId} doesn't own any manifest with reference {manifestReference}");

            // A manifest already validated keeps its outcome: an unreachable content, or a gateway down, says nothing
            // against it, while a failure would erase its metadata and take the video down.
            if (retrievalException is not null && videoManifest.IsValid is not null)
                ExceptionDispatchInfo.Throw(retrievalException);

            if (publishedVideoManifest.Manifest is not null)
            {
                //the manifests before v2.0 give direct swarm references as sources, where the SDK reads paths
                //relative to the manifest root. Reject them explicitly, or they would be stored with
                //unresolvable paths (EID-252).
                if (publishedVideoManifest.SchemaVersion is { Major: < 2 })
                {
                    validationErrors.Add(new ValidationError(
                        ValidationErrorType.UnsupportedManifestVersion,
                        $"Manifest schema v{publishedVideoManifest.SchemaVersion} is not supported"));

                    video.FailedManifestValidation(videoManifest, validationErrors);
                    await indexDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                    logger.VideoManifestValidationFailedWithErrors(videoId, manifestReference, null);

                    return;
                }

                videoMetadata = new VideoManifestMetadata(
                    publishedVideoManifest.Manifest.Title,
                    publishedVideoManifest.Manifest.Description,
                    (long)publishedVideoManifest.Manifest.Duration.TotalSeconds,
                    publishedVideoManifest.Manifest.VideoSources.Select(vs =>
                        new VideoSource(
                            vs.Uri,
                            vs.Metadata.Quality,
                            vs.Metadata.TotalSourceSize,
                            vs.Metadata.VideoType.ToString(),
                            vs.Metadata.Variants.Select(v =>
                                new VideoSourceVariant(
                                    v.Uri,
                                    v.Variant.Quality,
                                    v.Variant.Codecs,
                                    v.Variant.TotalSourceSize)),
                            vs.Metadata.AudioRenditions.Select(r =>
                                new VideoSourceAudioRendition(
                                    r.Uri,
                                    r.AudioRendition.TotalSourceSize)))),
                    publishedVideoManifest.Manifest.Thumbnail is null
                        ? null
                        : new Thumbnail(
                            publishedVideoManifest.Manifest.Thumbnail.AspectRatio,
                            publishedVideoManifest.Manifest.Thumbnail.Blurhash,
                            publishedVideoManifest.Manifest.Thumbnail.Sources.Select(ts =>
                                new ImageSource(
                                    ts.Metadata.Width,
                                    ts.Uri,
                                    ts.Metadata.ImageType.ToString()))),
                    publishedVideoManifest.Manifest.AspectRatio,
                    publishedVideoManifest.Manifest.CreatedAt.ToUnixTimeSeconds(),
                    publishedVideoManifest.Manifest.UpdatedAt?.ToUnixTimeSeconds(),
                    publishedVideoManifest.Manifest.PersonalDataRaw,
                    publishedVideoManifest.Manifest.IsNsfw);

                logger.VideoManifestValidationRetrievedManifest(videoId, manifestReference);
            }
            else
            {
                validationErrors.AddRange(publishedVideoManifest.ValidationErrors
                    .Select(ve => new ValidationError(ve.ErrorType, ve.ErrorMessage)));

                video.FailedManifestValidation(videoManifest, validationErrors);
                await indexDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                logger.VideoManifestValidationCantRetrieveManifest(videoId, manifestReference, retrievalException);

                return;
            }

            // Set result of validation.
            if (validationErrors.Count != 0)
            {
                video.FailedManifestValidation(videoManifest, validationErrors);

                logger.VideoManifestValidationFailedWithErrors(videoId, manifestReference, null);
            }
            else
            {
                video.SucceededManifestValidation(videoManifest, videoMetadata);

                logger.VideoManifestValidationSucceeded(videoId, manifestReference);
            }

            // Complete task.
            await indexDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
