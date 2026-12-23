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

using Elastic.Clients.Elasticsearch;
using Elastic.Transport;
using Etherna.EthernaIndex.Domain;
using Etherna.EthernaIndex.ElasticSearch.Options;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.EthernaIndex.ElasticSearch
{
    public class ElasticSearchServiceTest
    {
        // Consts.
        private const string CreatedIndexAnswer =
            """{"acknowledged":true,"shards_acknowledged":true,"index":"video"}""";
        private const string ExistingIndexAnswer =
            """{"error":{"root_cause":[{"type":"resource_already_exists_exception","reason":"index [video/x] already exists"}],"type":"resource_already_exists_exception","reason":"index [video/x] already exists"},"status":400}""";
        private const string RefusedMappingAnswer =
            """{"error":{"root_cause":[{"type":"mapper_parsing_exception","reason":"refused"}],"type":"mapper_parsing_exception","reason":"refused"},"status":400}""";

        // Tests.
        [Fact(Timeout = 30_000)]
        public async Task CreateIndexesAsync_WithANodeThatNeverAnswers_CreatesTheIndexOnTheNextNode()
        {
            // Arrange.
            var hungNodeRequests = new ConcurrentQueue<string>();
            await using var hungNode = await StartNodeAsync(
                hungNodeRequests,
                context => Task.Delay(Timeout.Infinite, context.RequestAborted));
            var answeringNodeRequests = new ConcurrentQueue<string>();
            await using var answeringNode = await StartNodeAsync(
                answeringNodeRequests,
                AnswerCreationWith(StatusCodes.Status200OK, CreatedIndexAnswer));

            //the hung node first, in the order the pool tries them
            using var nodePool = CreateNodePool(hungNode, answeringNode);
            using var settings = new ElasticsearchClientSettings(nodePool);
            var service = CreateService(settings);

            // Action.
            await service.CreateIndexesAsync().WaitAsync(TestContext.Current.CancellationToken);

            // Assert.
            Assert.NotEmpty(hungNodeRequests);
            Assert.Contains("PUT /video", answeringNodeRequests);
        }

        [Fact]
        public async Task CreateIndexesAsync_WithAnIndexThatAlreadyExists_DoesNotThrow()
        {
            // Arrange.
            var nodeRequests = new ConcurrentQueue<string>();
            await using var node = await StartNodeAsync(
                nodeRequests,
                AnswerCreationWith(StatusCodes.Status400BadRequest, ExistingIndexAnswer));

            using var nodePool = CreateNodePool(node);
            using var settings = new ElasticsearchClientSettings(nodePool);
            var service = CreateService(settings);

            // Action.
            await service.CreateIndexesAsync();

            // Assert.
            Assert.Contains("PUT /video", nodeRequests);
        }

        [Fact]
        public async Task CreateIndexesAsync_WithARefusedCreation_ThrowsTheReasonOfTheRefusal()
        {
            // Arrange.
            await using var node = await StartNodeAsync(
                [],
                AnswerCreationWith(StatusCodes.Status400BadRequest, RefusedMappingAnswer));

            using var nodePool = CreateNodePool(node);
            using var settings = new ElasticsearchClientSettings(nodePool);
            var service = CreateService(settings);

            // Action.
            var exception = await Assert.ThrowsAsync<TransportException>(service.CreateIndexesAsync);

            // Assert.
            Assert.Contains("mapper_parsing_exception", exception.Message, StringComparison.Ordinal);
        }

        // Helpers.
        private static RequestDelegate AnswerCreationWith(int statusCode, string body) =>
            async context =>
            {
                //anything else is the ping of the transport, a HEAD on the root
                if (!HttpMethods.IsPut(context.Request.Method))
                    return;

                context.Response.StatusCode = statusCode;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(body, context.RequestAborted);
            };

        private static StaticNodePool CreateNodePool(params WebApplication[] nodes) =>
            new(nodes.Select(n => new Uri(n.Urls.Single())), randomize: false);

        private static ElasticSearchService CreateService(ElasticsearchClientSettings settings) =>
            new(
                new ElasticsearchClient(settings),
                new Mock<IIndexDbContext>().Object,
                new OptionsWrapper<ElasticSearchOptions>(new ElasticSearchOptions()));

        private static async Task<WebApplication> StartNodeAsync(
            ConcurrentQueue<string> requests,
            RequestDelegate answer)
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls("http://127.0.0.1:0");

            var node = builder.Build();
            node.Run(context =>
            {
                requests.Enqueue($"{context.Request.Method} {context.Request.Path}");

                //the client refuses a server that doesn't declare itself as Elasticsearch
                context.Response.Headers["X-Elastic-Product"] = "Elasticsearch";

                return answer(context);
            });
            await node.StartAsync(TestContext.Current.CancellationToken);

            return node;
        }
    }
}
