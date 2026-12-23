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

using Etherna.EthernaIndex.Domain.Models;
using Etherna.EthernaIndex.Domain.Models.VideoAgg;
using Etherna.EthernaIndex.Persistence.Serializers;
using Etherna.MongoDB.Bson;
using Etherna.MongoDB.Bson.Serialization.Serializers;
using Etherna.Scrinium.Core;
using Etherna.Scrinium.Core.Options;
using Etherna.Scrinium.Core.Serialization;
using Etherna.Scrinium.Core.Serialization.Serializers;
using Etherna.SwarmSdk.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace Etherna.EthernaIndex.Persistence.ModelMaps.Index
{
    internal sealed class VideoManifestMap : IModelMapsCollector
    {
        public void Register(IDbContextEngine dbContextEngine)
        {
            /* Until v0.4.0 a validation error was a model of its own, with the type of the error beside its message:
             * the secondary schemas read the documents it stored into their messages. */
            dbContextEngine.MapRegistry.AddModelMap<VideoManifest>(
                "6427eadd-cb1a-4640-9405-d01816b3feef") //v0.4.0
                .AddSecondarySchema(
                    "d2ee14f7-2223-47e1-8b05-1426995d3233", //v0.3.15
                    mm =>
                    {
                        mm.AutoMap();

                        // A validation error was a document: only its message is read.
                        mm.GetMemberMap(m => m.ValidationErrors).SetSerializer(
                            new IEnumerableDeserializingAsCollectionSerializer<IEnumerable<string>, string, List<string>>(
                                new ValidationErrorDocumentSerializer()));
                    })
                .AddSecondarySchema(
                    "4d75fd4f-157a-4c0f-a5fa-e8a17ed28887", //v0.3.12
                    mm =>
                    {
                        mm.AutoMap();

                        // A validation error was a document: only its message is read.
                        mm.GetMemberMap(m => m.ValidationErrors).SetSerializer(
                            new IEnumerableDeserializingAsCollectionSerializer<IEnumerable<string>, string, List<string>>(
                                new ValidationErrorDocumentSerializer()));
                    },
                    fixDeserializedModelFunc: (_, m) =>
                        {
                            if (m.ExtraElements is null)
                                return Task.FromResult(m);
                                
                            //manifest reference
                            if (m.ExtraElements.TryGetValue("ManifestHash", out var manifestHashObj))
                                ReflectionHelper.SetValue(m, vm => vm.ManifestReference, SwarmReference.FromString((string)manifestHashObj));
                                
                            return Task.FromResult(m);
                        })
                .AddSecondarySchema(
                    "c32a815b-4667-4534-8276-eb3c1d812d09", //v0.3.9
                    mm =>
                    {
                        mm.AutoMap();

                        // A validation error was a document: only its message is read.
                        mm.GetMemberMap(m => m.ValidationErrors).SetSerializer(
                            new IEnumerableDeserializingAsCollectionSerializer<IEnumerable<string>, string, List<string>>(
                                new ValidationErrorDocumentSerializer()));
                    },
                    fixDeserializedModelFunc: (_, m) =>
                    {
                        if (m.ExtraElements is null)
                            return Task.FromResult(m);
                        
                        //manifest reference
                        if (m.ExtraElements.TryGetValue("Manifest", out var manifestObj))
                        {
                            var manifestDictionary = (Dictionary<string, object>)manifestObj;
                            if (manifestDictionary.TryGetValue("Hash", out var hashObj))
                                ReflectionHelper.SetValue(m, vm => vm.ManifestReference, SwarmReference.FromString((string)hashObj));
                        }
                        
                        return Task.FromResult(m);
                    })
                .AddSecondarySchema(
                    "a48b92d6-c02d-4b1e-b1b0-0526c4bcaa6e", //v0.3.4
                    mm =>
                    {
                        mm.AutoMap();

                        // A validation error was a document: only its message is read.
                        mm.GetMemberMap(m => m.ValidationErrors).SetSerializer(
                            new IEnumerableDeserializingAsCollectionSerializer<IEnumerable<string>, string, List<string>>(
                                new ValidationErrorDocumentSerializer()));
                    },
                    fixDeserializedModelFunc: (_, m) =>
                    {
                        if (m.ExtraElements is null)
                            return Task.FromResult(m);
                        
                        //manifest reference
                        if (m.ExtraElements.TryGetValue("Manifest", out var manifestObj))
                        {
                            var manifestDictionary = (Dictionary<string, object>)manifestObj;
                            if (manifestDictionary.TryGetValue("Hash", out var hashObj))
                                ReflectionHelper.SetValue(m, vm => vm.ManifestReference, SwarmReference.FromString((string)hashObj));
                        }

                        // Verify if there isn't any validation error.
                        if (!m.ValidationErrors.Any())
                        {
                            // Extract metadata.
                            var title = m.ExtraElements.TryGetValue("Title", out var titleObj) ?
                                (string)titleObj : "";
                            var description = m.ExtraElements.TryGetValue("Description", out var descriptionObj) ?
                                (string)descriptionObj : "";
                            var duration = m.ExtraElements.TryGetValue("Duration", out var durationObj) ?
                                (long)(durationObj ?? 0L) : 0L;
                            var sources = m.ExtraElements.TryGetValue("Sources", out var sourcesObj) ?
                                new ExtraElementsSerializer(dbContextEngine).DeserializeValue<List<VideoSource>>(sourcesObj) :
                                [];
                            var thumbnail = m.ExtraElements.TryGetValue("Thumbnail", out var thumbnailObj) ?
                                new ExtraElementsSerializer(dbContextEngine).DeserializeValue<Thumbnail>(thumbnailObj) :
                                null;
                            var personalData = m.ExtraElements.TryGetValue("PersonalData", out var personalDataObj) ?
                                (string?)personalDataObj : null;

                            // Update model.
                            var metadata = new VideoManifestMetadata(
                                title,
                                description,
                                duration,
                                sources,
                                thumbnail,
                                0,
                                0,
                                null,
                                personalData,
                                false);
                            ReflectionHelper.SetValue(m, vm => vm.Metadata!, metadata);
                        }

                        return Task.FromResult(m);
                    })
                .AddSecondarySchema(
                    "dc33442b-ae1e-428b-8b63-5dafbf192ba8", //v0.3.0
                    mm =>
                    {
                        mm.AutoMap();

                        // A validation error was a document: only its message is read.
                        mm.GetMemberMap(m => m.ValidationErrors).SetSerializer(
                            new IEnumerableDeserializingAsCollectionSerializer<IEnumerable<string>, string, List<string>>(
                                new ValidationErrorDocumentSerializer()));

                        // Set renamed members.
                        mm.GetMemberMap(m => m.ValidationErrors).SetElementName("ErrorValidationResults");
                    },
                    fixDeserializedModelFunc: (_, m) =>
                    {
                        if (m.ExtraElements is null)
                            return Task.FromResult(m);
                        
                        //manifest reference
                        if (m.ExtraElements.TryGetValue("Manifest", out var manifestObj))
                        {
                            var manifestDictionary = (Dictionary<string, object>)manifestObj;
                            if (manifestDictionary.TryGetValue("Hash", out var hashObj))
                                ReflectionHelper.SetValue(m, vm => vm.ManifestReference, SwarmReference.FromString((string)hashObj));
                        }

                        // Verify if there isn't any validation error.
                        if (!m.ValidationErrors.Any())
                        {
                            // Extract metadata.
                            var title = m.ExtraElements.TryGetValue("Title", out var titleObj) ?
                                (string)titleObj : "";
                            var description = m.ExtraElements.TryGetValue("Description", out var descriptionObj) ?
                                (string)descriptionObj : "";
                            var duration = m.ExtraElements.TryGetValue("Duration", out var durationObj) ?
                                (long)(double)(durationObj ?? 0.0) : 0L; //was double
                            var sources = m.ExtraElements.TryGetValue("Sources", out var sourcesObj) ?
                                new ExtraElementsSerializer(dbContextEngine).DeserializeValue<List<VideoSource>>(sourcesObj) :
                                [];
                            var thumbnail = m.ExtraElements.TryGetValue("Thumbnail", out var thumbnailObj) ?
                                new ExtraElementsSerializer(dbContextEngine).DeserializeValue<Thumbnail>(thumbnailObj) :
                                null;
                            var personalData = m.ExtraElements.TryGetValue("PersonalData", out var personalDataObj) ?
                                (string?)personalDataObj : null;

                            // Update model.
                            var metadata = new VideoManifestMetadata(
                                title,
                                description,
                                duration,
                                sources,
                                thumbnail,
                                0,
                                0,
                                null,
                                personalData,
                                false);
                            ReflectionHelper.SetValue(m, vm => vm.Metadata!, metadata);
                        }

                        return Task.FromResult(m);
                    })
                .AddSecondarySchema(
                    "ec578080-ccd2-4d49-8a76-555b10a5dad5",  //dev (pre v0.3.0), published for WAM event
                    mm =>
                    {
                        mm.AutoMap();

                        // A validation error was a document: only its message is read.
                        mm.GetMemberMap(m => m.ValidationErrors).SetSerializer(
                            new IEnumerableDeserializingAsCollectionSerializer<IEnumerable<string>, string, List<string>>(
                                new ValidationErrorDocumentSerializer()));

                        // Set renamed members.
                        mm.GetMemberMap(m => m.ValidationErrors).SetElementName("ErrorValidationResults");
                    },
                    fixDeserializedModelFunc: (_, m) =>
                    {
                        if (m.ExtraElements is null)
                            return Task.FromResult(m);
                        
                        //manifest reference
                        if (m.ExtraElements.TryGetValue("Manifest", out var manifestObj))
                        {
                            var manifestDictionary = (Dictionary<string, object>)manifestObj;
                            if (manifestDictionary.TryGetValue("Hash", out var hashObj))
                                ReflectionHelper.SetValue(m, vm => vm.ManifestReference, SwarmReference.FromString((string)hashObj));
                        }

                        // Verify if there isn't any validation error.
                        if (!m.ValidationErrors.Any())
                        {
                            // Extract metadata.
                            var title = m.ExtraElements.TryGetValue("Title", out var titleObj) ?
                                (string)titleObj : "";
                            var description = m.ExtraElements.TryGetValue("Description", out var descriptionObj) ?
                                (string)descriptionObj : "";
                            var duration = m.ExtraElements.TryGetValue("Duration", out var durationObj) ?
                                (long)(double)(durationObj ?? 0.0) : 0L; //was double
                            var sources = m.ExtraElements.TryGetValue("Sources", out var sourcesObj) ?
                                new ExtraElementsSerializer(dbContextEngine).DeserializeValue<List<VideoSource>>(sourcesObj) :
                                [];
                            var thumbnail = m.ExtraElements.TryGetValue("Thumbnail", out var thumbnailObj) ?
                                new ExtraElementsSerializer(dbContextEngine).DeserializeValue<Thumbnail>(thumbnailObj) :
                                null;
                            var personalData = m.ExtraElements.TryGetValue("PersonalData", out var personalDataObj) ?
                                (string?)personalDataObj : null;

                            // Update model.
                            var metadata = new VideoManifestMetadata(
                                title,
                                description,
                                duration,
                                sources,
                                thumbnail,
                                0,
                                0,
                                null,
                                personalData,
                                false);
                            ReflectionHelper.SetValue(m, vm => vm.Metadata!, metadata);
                        }

                        return Task.FromResult(m);
                    });

            /* Until v0.4.0 the metadata of a manifest were kept in models of their own for each schema version of
             * the manifest: the secondary schemas read the documents those models stored into the single one. */
            dbContextEngine.MapRegistry.AddModelMap<VideoManifestMetadata>(
                "424017d7-c0e8-4c82-af53-6f2a59ef8aeb") //v0.4.0
                .AddSecondarySchema(
                    "eff75fd8-54ea-437f-862b-782a153416bc") //v0.3.9, manifest v2
                .AddSecondarySchema(
                    "8bc43b2f-985b-443c-9a16-e9420a8a1d9d", //v0.3.9, manifest v1
                    mm =>
                    {
                        mm.AutoMap();

                        // The creation time could be stored as null: the fix function reads it.
                        mm.UnmapMember(m => m.CreatedAt);
                    },
                    fixDeserializedModelFunc: (_, m) =>
                    {
                        if (m.ExtraElements is not null &&
                            m.ExtraElements.TryGetValue("CreatedAt", out var createdAtObj) &&
                            createdAtObj is not null)
                            ReflectionHelper.SetValue(m, mm => mm.CreatedAt, Convert.ToInt64(createdAtObj, CultureInfo.InvariantCulture));

                        return Task.FromResult(m);
                    });

            dbContextEngine.MapRegistry.AddModelMap<Thumbnail>(
                "5069ec4e-0d41-466e-812c-7ccda2fc3726") //v0.4.0
                .AddSecondarySchema(
                    "36966654-d85c-455b-b870-7b49e1124e6d") //v0.3.9, manifest v2
                .AddSecondarySchema(
                    "91ce6fdc-b59a-46bc-9ad0-7a8608cdfa1c", //v0.3.0, manifest v1
                    mm =>
                    {
                        mm.AutoMap();

                        // The sources were a dictionary from the width to the reference: the fix function reads it.
                        mm.UnmapMember(t => t.Sources);
                    },
                    fixDeserializedModelFunc: (_, t) =>
                    {
                        if (t.ExtraElements is not null &&
                            t.ExtraElements.TryGetValue("Sources", out var sourcesObj))
                            ReflectionHelper.SetValue(
                                t,
                                tt => tt.Sources,
                                ((Dictionary<string, object>)sourcesObj).Select(s => new ImageSource(
                                    int.Parse(s.Key.Replace("w", "", StringComparison.OrdinalIgnoreCase), CultureInfo.InvariantCulture),
                                    SwarmReference.FromString((string)s.Value),
                                    null)));

                        return Task.FromResult(t);
                    })
                .AddFallbackSchema(mm => //dev (pre v0.3.0), published for WAM event
                    {
                        mm.AutoMap();

                        // Set members with custom name.
                        mm.GetMemberMap(t => t.Blurhash).SetElementName("BlurHash");

                        // The sources were a dictionary from the width to the reference: the fix function reads it.
                        mm.UnmapMember(t => t.Sources);
                    },
                    fixDeserializedModelFunc: (_, t) =>
                    {
                        if (t.ExtraElements is not null &&
                            t.ExtraElements.TryGetValue("Sources", out var sourcesObj))
                            ReflectionHelper.SetValue(
                                t,
                                tt => tt.Sources,
                                ((Dictionary<string, object>)sourcesObj).Select(s => new ImageSource(
                                    int.Parse(s.Key.Replace("w", "", StringComparison.OrdinalIgnoreCase), CultureInfo.InvariantCulture),
                                    SwarmReference.FromString((string)s.Value),
                                    null)));

                        return Task.FromResult(t);
                    });

            dbContextEngine.MapRegistry.AddModelMap<ImageSource>(
                "60a7b931-7963-4064-8d0d-c5cac866589a") //v0.4.0
                .AddSecondarySchema(
                    "1fbae0a8-9ee0-40f0-a8ad-21a0083fcb66"); //v0.3.9, manifest v2

            dbContextEngine.MapRegistry.AddModelMap<VideoSource>(
                "1075a495-b3a5-404e-9806-43de7de86a69") //v0.4.0
                .AddSecondarySchema(
                    "91231db0-aded-453e-8178-f28a0a19776a") //v0.3.9, manifest v2
                .AddSecondarySchema(
                    "ca9caff9-df18-4101-a362-f8f449bb2aac", //v0.3.0, manifest v1
                    mm =>
                    {
                        mm.AutoMap();

                        // The path was the reference of the content.
                        mm.GetMemberMap(s => s.Path).SetElementName("Reference");

                        // The size could be stored as null: the fix function reads it.
                        mm.UnmapMember(s => s.Size);
                    },
                    fixDeserializedModelFunc: (_, s) =>
                    {
                        //a manifest v1 had mp4 sources only, and didn't declare their type
                        s.Type = "mp4";

                        if (s.ExtraElements is not null &&
                            s.ExtraElements.TryGetValue("Size", out var sizeObj) &&
                            sizeObj is not null)
                            s.Size = Convert.ToInt64(sizeObj, CultureInfo.InvariantCulture);

                        return Task.FromResult(s);
                    })
                .AddFallbackSchema(mm => //dev (pre v0.3.0), published for WAM event
                    {
                        mm.AutoMap();

                        // The path was the reference of the content.
                        mm.GetMemberMap(s => s.Path).SetElementName("Reference");

                        // The size could be stored as null: the fix function reads it.
                        mm.UnmapMember(s => s.Size);
                    },
                    fixDeserializedModelFunc: (_, s) =>
                    {
                        //a manifest v1 had mp4 sources only, and didn't declare their type
                        s.Type = "mp4";

                        if (s.ExtraElements is not null &&
                            s.ExtraElements.TryGetValue("Size", out var sizeObj) &&
                            sizeObj is not null)
                            s.Size = Convert.ToInt64(sizeObj, CultureInfo.InvariantCulture);

                        return Task.FromResult(s);
                    });

            dbContextEngine.MapRegistry.AddModelMap<VideoSourceAudioRendition>(
                "efe776b0-66bd-488a-8aee-0367ef8133b5"); //v0.4.0

            dbContextEngine.MapRegistry.AddModelMap<VideoSourceVariant>(
                "d55e6552-ccb6-4642-a158-a6879d87ce38"); //v0.4.0
        }

        /// <summary>
        /// Preview information serializer
        /// </summary>
        /// <param name="originDelete">Reaction of the referencing documents to the manifest deletion</param>
        public static ReferenceSerializer<VideoManifest, string> PreviewInfoSerializer(IDbContextEngine dbContextEngine, OriginDeleteMode originDelete) =>
            new(dbContextEngine, config =>
            {
                config.OriginDelete = originDelete;
                config.AddModelMap<ModelBase>("23889d7e-fb5e-4245-871f-2d63baed10d1");
                config.AddModelMap<EntityModelBase>("c6e9e564-293a-4fc4-a3fc-c4a05827f5e7", mm =>
                {
                    mm.MapMember(m => m.CreationDateTime);
                });
                config.AddModelMap<EntityModelBase<string>>("d71a8188-9baa-4454-8fba-9cc547bee291", mm =>
                {
                    mm.MapIdMember(m => m.Id);
                    mm.IdMemberMap.SetSerializer(new StringSerializer(BsonType.ObjectId));
                });
                config.AddModelMap<VideoManifest>(
                    "8c4b7808-bc93-47c5-a4f3-68c1ce666311", //v0.3.20
                    mm =>
                    {
                        mm.MapMember(m => m.IsValid);
                        mm.MapMember(m => m.ManifestReference);

                        //*** Add again after https://etherna.atlassian.net/browse/MODM-163
                        //mm.MapMember(m => m.Duration).SetSerializer( //could be float in old documents
                        //    new NullableSerializer<long>(
                        //        new Int64Serializer(BsonType.Int64, new RepresentationConverter(false, true))));
                        //mm.MapMember(m => m.Thumbnail);
                        //mm.MapMember(m => m.Title);
                        //******
                    })
                    /* The manifest reference of this summary was stored as "ManifestHash" until
                     * v0.3.15, and as a nested "Manifest" document with its "Hash" before v0.3.12,
                     * all three shapes under the schema id of the first one: this schema reads the
                     * documents carrying the second, and the ones carrying the first complete the
                     * member from their origin document at their first read or write. */
                    .AddSecondarySchema(
                        "f7966611-14aa-4f18-92f4-8697b4927fb6", //v0.3.0
                        mm =>
                        {
                            mm.MapMember(m => m.IsValid);
                            mm.MapMember(m => m.ManifestReference).SetElementName("ManifestHash");
                        });
            });

        /// <summary>
        /// Reference serializer
        /// </summary>
        /// <param name="originDelete">Reaction of the referencing documents to the manifest deletion</param>
        public static ReferenceSerializer<VideoManifest, string> ReferenceSerializer(IDbContextEngine dbContextEngine, OriginDeleteMode originDelete) =>
            new(dbContextEngine, config =>
            {
                config.OriginDelete = originDelete;
                config.AddModelMap<ModelBase>("753d17b7-20b9-40d2-a076-3df48b463465");
                config.AddModelMap<EntityModelBase>("7f7d2ecf-6950-4577-8a83-6d803353d762", _ => { });
                config.AddModelMap<EntityModelBase<string>>("e70b01d6-fec4-4cb6-9a1b-24406ccb058d", mm =>
                {
                    mm.MapIdMember(m => m.Id);
                    mm.IdMemberMap.SetSerializer(new StringSerializer(BsonType.ObjectId));
                });
                config.AddModelMap<VideoManifest>("1ca89e6c-716c-4936-b7dc-908c057a3e41", _ => { });
            });
    }
}
