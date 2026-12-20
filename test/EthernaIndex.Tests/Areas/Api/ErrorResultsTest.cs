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

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.EthernaIndex.Areas.Api
{
    public class ErrorResultsTest
    {
        // Tests.
        [Fact]
        public async Task GetErrorResult_WritesTheMessageAsJsonString()
        {
            // Arrange.
            await using var serviceProvider = new ServiceCollection()
                .AddLogging()
                .BuildServiceProvider();
            using var responseBody = new MemoryStream();
            var httpContext = new DefaultHttpContext
            {
                RequestServices = serviceProvider,
                Response = { Body = responseBody }
            };

            // Action.
            await ErrorResults.GetErrorResult(StatusCodes.Status409Conflict, "Reference is duplicated").ExecuteAsync(httpContext);

            // Assert.
            responseBody.Position = 0;
            using var body = await JsonDocument.ParseAsync(
                responseBody,
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(StatusCodes.Status409Conflict, httpContext.Response.StatusCode);
            Assert.Equal("application/json; charset=utf-8", httpContext.Response.ContentType);
            Assert.Equal(JsonValueKind.String, body.RootElement.ValueKind);
            Assert.Equal("Reference is duplicated", body.RootElement.GetString());
        }
    }
}
