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

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.EthernaIndex.Configs.OpenApi
{
    public class ComponentSchemaTransformerTest
    {
        // Consts.
        private const string DocumentName = "test";

        // Classes.
        internal sealed class ErrorDto
        {
            public ErrorKind Kind { get; }
            [Obsolete("Use Kind instead"), JsonPropertyOrder(-1)] //the component is built from the first property
            public ErrorKind Number { get; }
            public ErrorSeverity? Severity { get; }
            [Obsolete("Use Kind instead")]
            public string Text { get; } = "";
        }
        internal enum ErrorKind { First, Second }
        internal enum ErrorSeverity { Low, High }
        [Obsolete("Use ErrorDto instead")]
        internal sealed class OldErrorDto
        {
            public string Text { get; } = "";
        }
        internal sealed class ResultDto
        {
            public ErrorDto? Error { get; }
#pragma warning disable CS0618 // Type or member is obsolete
            public OldErrorDto? OldError { get; }
#pragma warning restore CS0618 // Type or member is obsolete
        }

        // Tests.
        [Fact]
        public async Task DeprecatedPropertyDoesNotDeprecateTheComponentOfItsType()
        {
            // Action.
            var schemas = await GetDocumentSchemasAsync();

            // Assert.
            var errorProperties = schemas.GetProperty(nameof(ErrorDto)).GetProperty("properties");
            Assert.False(IsDeprecated(schemas.GetProperty(nameof(ErrorKind))));
            Assert.False(IsDeprecated(errorProperties.GetProperty("kind")));

            //what is obsolete keeps its mark: the properties, as a reference and inline, and a type
            Assert.True(IsDeprecated(errorProperties.GetProperty("number")));
            Assert.True(IsDeprecated(errorProperties.GetProperty("text")));
            Assert.True(IsDeprecated(schemas.GetProperty("OldErrorDto")));
        }

        [Fact]
        public async Task NullableEnumPropertyDoesNotAddNullToTheComponentOfItsType()
        {
            // Action.
            var schemas = await GetDocumentSchemasAsync();

            // Assert.
            Assert.Equal(
                ["Low", "High"],
                schemas.GetProperty(nameof(ErrorSeverity)).GetProperty("enum").EnumerateArray().Select(v => v.GetString()));

            //the property is the nullable one
            var severityOptions = schemas.GetProperty(nameof(ErrorDto)).GetProperty("properties")
                .GetProperty("severity").GetProperty("oneOf").EnumerateArray().ToArray();
            Assert.Equal(2, severityOptions.Length);
            Assert.Equal("null", severityOptions[0].GetProperty("type").GetString());
            Assert.Equal("#/components/schemas/ErrorSeverity", severityOptions[1].GetProperty("$ref").GetString());
        }

        // Helpers.
        private static async Task<JsonElement> GetDocumentSchemasAsync()
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.ConfigureHttpJsonOptions(options =>
                options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
            builder.Services.AddOpenApi(DocumentName, options =>
                options.AddSchemaTransformer<ComponentSchemaTransformer>());
            await using var app = builder.Build();
            app.MapGet("/result", () => new ResultDto());
            await app.StartAsync(TestContext.Current.CancellationToken); //the api explorer sees the mapped endpoints only once the app has started

            var document = await app.Services
                .GetRequiredKeyedService<IOpenApiDocumentProvider>(DocumentName)
                .GetOpenApiDocumentAsync(TestContext.Current.CancellationToken);
            return JsonElement.Parse(await document.SerializeAsJsonAsync(
                    OpenApiSpecVersion.OpenApi3_2,
                    TestContext.Current.CancellationToken))
                .GetProperty("components").GetProperty("schemas");
        }

        private static bool IsDeprecated(JsonElement schema) =>
            schema.TryGetProperty("deprecated", out var deprecated) && deprecated.GetBoolean();
    }
}
