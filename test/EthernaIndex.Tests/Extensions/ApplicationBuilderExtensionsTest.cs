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
using Etherna.EthernaIndex.ElasticSearch;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.EthernaIndex.Extensions
{
    public class ApplicationBuilderExtensionsTest
    {
        // Tests.
        [Fact]
        public async Task CreateElasticIndexes_WithAnElasticsearchThatFails_DoesNotThrow()
        {
            // Arrange.
            var elasticRequests = 0;
            var elasticBuilder = WebApplication.CreateSlimBuilder();
            elasticBuilder.Logging.ClearProviders();
            elasticBuilder.WebHost.UseUrls("http://127.0.0.1:0");

            await using var elastic = elasticBuilder.Build();
            elastic.Run(context =>
            {
                Interlocked.Increment(ref elasticRequests);
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                return Task.CompletedTask;
            });
            await elastic.StartAsync(TestContext.Current.CancellationToken);

            var services = new ServiceCollection();
            services.AddElasticSearchServices(options => options.Urls = [elastic.Urls.Single()]);
            services.AddScoped(_ => new Mock<IIndexDbContext>().Object);
            await using var serviceProvider = services.BuildServiceProvider();
            var app = new ApplicationBuilder(serviceProvider);

            // Action.
            //the step blocks on the creation, as in Program: keep it off the synchronization context of the test
            await Task.Run(app.CreateElasticIndexes, TestContext.Current.CancellationToken);

            // Assert.
            Assert.NotEqual(0, elasticRequests);
        }
    }
}
