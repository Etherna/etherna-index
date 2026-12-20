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

using Etherna.DomainEvents;
using Etherna.EthernaIndex.Domain.Models;
using Etherna.EthernaIndex.Domain.Models.VideoAgg;
using Etherna.EthernaIndex.Persistence.Helpers;
using Etherna.MongoDB.Bson;
using Etherna.MongoDB.Bson.IO;
using Etherna.MongoDB.Bson.Serialization;
using Etherna.MongoDB.Driver;
using Etherna.Scrinium.Core.Serialization.Serializers;
using Etherna.Scrinium.Core.Utility;
using Etherna.SwarmSdk.Models;
using Microsoft.Extensions.Logging;
using Moq;
using System;
using Xunit;

namespace Etherna.EthernaIndex.Persistence.ModelMaps
{
    /// <summary>
    /// Round trip tests: a stored document deserialized and serialized back must come out in the
    /// shape the active schemas declare. They cover what a deserialization test can't see, a
    /// summary whose reference schema changed the element of a member since it was written.
    /// </summary>
    public class IndexDbContextSerializationTest
    {
        // Fields.
        private readonly IndexDbContext dbContext;
        private readonly Mock<IMongoDatabase> mongoDatabaseMock = new();

        // Constructor.
        public IndexDbContextSerializationTest()
        {
            // Setup dbContext.
            var eventDispatcherMock = new Mock<IEventDispatcher>();
            var loggerMock = new Mock<ILogger<IndexDbContext>>();
            dbContext = new IndexDbContext(eventDispatcherMock.Object, loggerMock.Object);

            DbContextMockHelper.InitializeDbContextMock(dbContext, mongoDatabaseMock);
        }

        // Tests.
        [Fact]
        public void VideoManifestWritesTheMetadataOfAManifestV1InTheirCurrentShape()
        {
            /* Until v0.4.0 the metadata of a manifest v1 were stored by a model of their own, with the
             * reference of each content where the current one has a path, and the thumbnail sources as a
             * dictionary by width: a manifest stored then deserializes through the secondary schemas, and
             * writes back the shape of the single model under its schema ids, with nothing left of the
             * old one. */

            // Setup.
            var sourceDocument =
                """
                {
                    "_id" : ObjectId("64b3ff1f70673319b83d4343"),
                    "_m" : "c32a815b-4667-4534-8276-eb3c1d812d09",
                    "CreationDateTime" : ISODate("2023-07-16T14:30:55.121+0000"),
                    "IsValid" : true,
                    "Manifest" : {
                        "_m" : "27edd50c-dd67-44d8-84ea-1eedcfe481e8",
                        "Hash" : "765a93649a58db3a4a85d800aa8111b13c7082e081b5ea186885d95cdd232dcb"
                    },
                    "Metadata" : {
                        "_m" : "8bc43b2f-985b-443c-9a16-e9420a8a1d9d",
                        "_t" : "VideoManifestMetadataV1",
                        "Description" : "Test description",
                        "Duration" : NumberLong(420),
                        "Sources" : [
                            {
                                "_m" : "ca9caff9-df18-4101-a362-f8f449bb2aac",
                                "Bitrate" : NumberInt(560000),
                                "Quality" : "720p",
                                "Reference" : "5370D45B2CA38F480B53334163FEF3BEECD4D048B398852B33DD4F568C329956",
                                "Size" : NumberLong(100000000)
                            }
                        ],
                        "Thumbnail" : {
                            "_m" : "91ce6fdc-b59a-46bc-9ad0-7a8608cdfa1c",
                            "AspectRatio" : 1.7699999809265137,
                            "Blurhash" : "LEHV6nWB2yk8pyo0adR*.7kCMdnj",
                            "Sources" : {
                                "480w" : "A01F2EFCB975C9602F420700B7B39EC174B8378462B95871A1CC0EB786AAD2B6"
                            }
                        },
                        "Title" : "Mocked sample video",
                        "BatchId" : "36b7efd913ca4cf880b8eeac5093fa27b0825906c600685b6abdd6566e6cfe8f",
                        "CreatedAt" : NumberLong(123456),
                        "UpdatedAt" : NumberLong(234567),
                        "PersonalData" : "{\"test\":\"sample\"}"
                    },
                    "ValidationErrors" : [ ],
                    "ValidationTime" : ISODate("2023-07-16T14:32:14.321+0000")
                }
                """;

            var modelMapSerializer = new ModelMapSerializer<VideoManifest>(dbContext.Engine);
            using var dbExecutionContext = new DbExecutionContextHandler(dbContext);

            using var documentReader = new JsonReader(sourceDocument);
            var videoManifest = modelMapSerializer.Deserialize(BsonDeserializationContext.CreateRoot(documentReader));

            // Action.
            var serializedDocument = new BsonDocument();
            using (var bsonWriter = new BsonDocumentWriter(serializedDocument))
                modelMapSerializer.Serialize(
                    BsonSerializationContext.CreateRoot(bsonWriter),
                    new BsonSerializationArgs { NominalType = typeof(VideoManifest) },
                    videoManifest);

            // Assert.
            var metadata = serializedDocument["Metadata"].AsBsonDocument;
            Assert.Equal("424017d7-c0e8-4c82-af53-6f2a59ef8aeb", metadata["_s"].AsString);
            Assert.Equal(123456, metadata["CreatedAt"].AsInt64);
            Assert.False(metadata.Contains("_t"));
            Assert.False(metadata.Contains("BatchId"));

            //the reference of the content is the path of the source, which had no type to declare
            var source = Assert.Single(metadata["Sources"].AsBsonArray).AsBsonDocument;
            Assert.Equal("1075a495-b3a5-404e-9806-43de7de86a69", source["_s"].AsString);
            Assert.Equal(560000, source["Bitrate"].AsInt32);
            Assert.Equal(
                new SwarmUri(new SwarmReference("5370D45B2CA38F480B53334163FEF3BEECD4D048B398852B33DD4F568C329956"), null),
                SwarmUri.FromString(source["Path"].AsString));
            Assert.Equal(100000000, source["Size"].AsInt64);
            Assert.Equal("mp4", source["Type"].AsString);
            Assert.False(source.Contains("Reference"));

            //the dictionary of the thumbnail sources is the list of the current ones
            var thumbnail = metadata["Thumbnail"].AsBsonDocument;
            Assert.Equal("5069ec4e-0d41-466e-812c-7ccda2fc3726", thumbnail["_s"].AsString);
            var thumbnailSource = Assert.Single(thumbnail["Sources"].AsBsonArray).AsBsonDocument;
            Assert.Equal(
                new SwarmUri(new SwarmReference("A01F2EFCB975C9602F420700B7B39EC174B8378462B95871A1CC0EB786AAD2B6"), null),
                SwarmUri.FromString(thumbnailSource["Path"].AsString));
            Assert.True(thumbnailSource["Type"].IsBsonNull);
            Assert.Equal(480, thumbnailSource["Width"].AsInt32);

            //and what is written reads back as it was read
            using var rewrittenDocumentReader = new BsonDocumentReader(serializedDocument);
            var rewrittenVideoManifest = modelMapSerializer.Deserialize(BsonDeserializationContext.CreateRoot(rewrittenDocumentReader));
            Assert.Equal(videoManifest.Metadata!.Sources, rewrittenVideoManifest.Metadata!.Sources);
            Assert.Equal(videoManifest.Metadata.Thumbnail, rewrittenVideoManifest.Metadata.Thumbnail);
        }

        [Fact]
        public void VideoReadsTheManifestPreviewWrittenByTheCurrentSchema()
        {
            /* The preview summary written by the current schema carries its denormalized members:
             * they read from the video document, without loading the manifest one. */

            // Setup.
            var sourceDocument =
                """
                {
                    "_id" : ObjectId("625df43c74679c25b6c157ec"),
                    "_s" : "d0c48dd8-0887-4ac5-80e5-9b08c5dc77f1",
                    "CreationDateTime" : ISODate("2022-04-18T23:29:00.840+0000"),
                    "IsFrozen" : false,
                    "LastValidManifest" : {
                        "_s" : "8c4b7808-bc93-47c5-a4f3-68c1ce666311",
                        "CreationDateTime" : ISODate("2022-04-18T23:29:00.919+0000"),
                        "_id" : ObjectId("625df43c74679c25b6c157ed"),
                        "IsValid" : true,
                        "ManifestReference" : "e15d54efa42840e74fde05137450f42e8c41f51f7541b1a6999eaa51fde04408"
                    },
                    "Owner" : {
                        "_s" : "caa0968f-4493-485b-b8d0-bc40942e8684",
                        "_id" : ObjectId("625df43c74679c25b6c157eb"),
                        "SharedInfoId" : "625da02c2752994b203d3681"
                    },
                    "TotDownvotes" : NumberLong(0),
                    "TotUpvotes" : NumberLong(0),
                    "VideoManifests" : [ ]
                }
                """;

            DbContextMockHelper.SetupCollectionMock(mongoDatabaseMock, dbContext.Videos);
            DbContextMockHelper.SetupCollectionMock(mongoDatabaseMock, dbContext.VideoManifests);
            DbContextMockHelper.SetupCollectionMock(mongoDatabaseMock, dbContext.Users);

            var modelMapSerializer = new ModelMapSerializer<Video>(dbContext.Engine);
            using var dbExecutionContext = new DbExecutionContextHandler(dbContext);

            // Action.
            using var documentReader = new JsonReader(sourceDocument);
            var video = modelMapSerializer.Deserialize(BsonDeserializationContext.CreateRoot(documentReader));

            // Assert.
            //the denormalized members read from the video document, through the active schema
            var manifestPreview = video.LastValidManifest!;
            Assert.Equal(
                new SwarmReference("e15d54efa42840e74fde05137450f42e8c41f51f7541b1a6999eaa51fde04408"),
                manifestPreview.ManifestReference);
            Assert.True(manifestPreview.IsValid);
            Assert.Equal("625df43c74679c25b6c157ed", manifestPreview.Id);
        }

        [Fact]
        public void VideoWritesTheManifestPreviewInItsCurrentShape()
        {
            /* The manifest reference of the preview summary was stored as "ManifestHash" until
             * v0.3.15, under the schema id the current shape kept until v0.3.20: a video stored
             * then deserializes through the secondary schema, and writes back the current
             * element name under the current schema id, without reading the origin document. */

            // Setup.
            var sourceDocument =
                """
                {
                    "_id" : ObjectId("625df43c74679c25b6c157ec"),
                    "_m" : "d0c48dd8-0887-4ac5-80e5-9b08c5dc77f1",
                    "CreationDateTime" : ISODate("2022-04-18T23:29:00.840+0000"),
                    "IsFrozen" : false,
                    "LastValidManifest" : {
                        "_m" : "f7966611-14aa-4f18-92f4-8697b4927fb6",
                        "CreationDateTime" : ISODate("2022-04-18T23:29:00.919+0000"),
                        "_id" : ObjectId("625df43c74679c25b6c157ed"),
                        "IsValid" : true,
                        "ManifestHash" : "e15d54efa42840e74fde05137450f42e8c41f51f7541b1a6999eaa51fde04408"
                    },
                    "Owner" : {
                        "_m" : "caa0968f-4493-485b-b8d0-bc40942e8684",
                        "_id" : ObjectId("625df43c74679c25b6c157eb"),
                        "SharedInfoId" : "625da02c2752994b203d3681"
                    },
                    "TotDownvotes" : NumberLong(0),
                    "TotUpvotes" : NumberLong(0),
                    "VideoManifests" : [
                        {
                            "_m" : "1ca89e6c-716c-4936-b7dc-908c057a3e41",
                            "_id" : ObjectId("625df43c74679c25b6c157ed")
                        }
                    ]
                }
                """;

            DbContextMockHelper.SetupCollectionMock(mongoDatabaseMock, dbContext.Videos);
            DbContextMockHelper.SetupCollectionMock(mongoDatabaseMock, dbContext.VideoManifests);
            DbContextMockHelper.SetupCollectionMock(mongoDatabaseMock, dbContext.Users);

            var modelMapSerializer = new ModelMapSerializer<Video>(dbContext.Engine);
            using var dbExecutionContext = new DbExecutionContextHandler(dbContext);

            using var documentReader = new JsonReader(sourceDocument);
            var video = modelMapSerializer.Deserialize(BsonDeserializationContext.CreateRoot(documentReader));

            // Action.
            var serializedDocument = new BsonDocument();
            using (var bsonWriter = new BsonDocumentWriter(serializedDocument))
                modelMapSerializer.Serialize(
                    BsonSerializationContext.CreateRoot(bsonWriter),
                    new BsonSerializationArgs { NominalType = typeof(Video) },
                    video);

            // Assert.
            //the secondary schema read the element the summary was stored with: the reference is
            //written back whole, instead of the default value of a member nothing filled
            var manifestPreview = serializedDocument["LastValidManifest"].AsBsonDocument;
            Assert.Equal(
                "e15d54efa42840e74fde05137450f42e8c41f51f7541b1a6999eaa51fde04408",
                manifestPreview["ManifestReference"].AsString);
            Assert.True(manifestPreview["IsValid"].AsBoolean);
            Assert.Equal("8c4b7808-bc93-47c5-a4f3-68c1ce666311", manifestPreview["_s"].AsString);
            //the element the summary was stored with doesn't survive the rewrite
            Assert.False(manifestPreview.Contains("ManifestHash"));
        }
    }
}
