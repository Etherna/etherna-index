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
using Etherna.Authentication.AspNetCore;
using Etherna.EthernaIndex.Configs;
using Etherna.EthernaIndex.Domain.Models.UserAgg;
using Etherna.EthernaIndex.Extensions;
using Etherna.EthernaIndex.Services.Domain;
using Etherna.SwarmSdk.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.EthernaIndex.Areas.Api
{
    public partial class IndexApiMapperTest
    {
        // Consts.
        private const string ActiveUserAddress = "0x1111111111111111111111111111111111111111";
        private const string BannedUserAddress = "0x2222222222222222222222222222222222222222";

        // Classes.
        /// <summary>
        /// Stands in for the bearer authentication of the host: the token lists the claims of the caller, as a query string.
        /// </summary>
        private sealed class ClaimsTokenAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
        {
            protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            {
                if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var authorization))
                    return Task.FromResult(AuthenticateResult.NoResult());

                var claims = QueryHelpers.ParseQuery(authorization.Parameter)
                    .SelectMany(pair => pair.Value.Select(value => new Claim(pair.Key, value!)));
                return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(
                    new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)),
                    Scheme.Name)));
            }
        }

        // Tests.
        [Theory]
        [InlineData(null, HttpStatusCode.Unauthorized)]
        [InlineData("ether_address=" + ActiveUserAddress, HttpStatusCode.Forbidden)] //neither the index scope nor the administrator role
        [InlineData("ether_address=" + BannedUserAddress + "&scope=userApi.index&role=ADMINISTRATOR", HttpStatusCode.Forbidden)] //banned, with both
        public async Task MapIndexApi_RoutesNotAllowingAnonymous_RefuseTheCaller(
            string? token,
            HttpStatusCode expectedStatus)
        {
            // Arrange.
            await using var app = await StartApiAsync();
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

            var routes = app.Services.GetRequiredService<EndpointDataSource>().Endpoints
                .OfType<RouteEndpoint>()
                .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null)
                .Select(endpoint => (
                    Method: endpoint.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods.Single(),
                    Path: RouteParameterRegex().Replace(endpoint.RoutePattern.RawText!, "x")))
                .ToArray();

            // Action.
            var unexpectedAnswers = new List<string>();
            foreach (var (method, path) in routes)
            {
                using var response = await SendAsync(client, method, path, token);
                if (response.StatusCode != expectedStatus)
                    unexpectedAnswers.Add($"{method} {path}: {(int)response.StatusCode}");
            }

            // Assert.
            Assert.NotEmpty(routes);
            Assert.True(unexpectedAnswers.Count == 0, string.Join(Environment.NewLine, unexpectedAnswers));
        }

        [Theory]
        [InlineData("DELETE", "comments/x")]
        [InlineData("DELETE", "videos/x")]
        [InlineData("GET", "users/current")]
        [InlineData("POST", "videos")]
        [InlineData("POST", "videos/create2")]
        [InlineData("POST", "videos/x/comments")]
        [InlineData("POST", "videos/x/comments2")]
        [InlineData("POST", "videos/x/manifest/x/reports")]
        [InlineData("POST", "videos/x/votes")]
        [InlineData("PUT", "videos/comments/x")]
        [InlineData("PUT", "videos/x")]
        [InlineData("PUT", "videos/x/update2")]
        public async Task MapIndexApi_UserRoute_AdmitsUserWithIndexScope(string method, string path)
        {
            // Arrange.
            await using var app = await StartApiAsync();
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

            // Action.
            using var response = await SendAsync(
                client,
                method,
                "/api/v0.3/" + path,
                "ether_address=" + ActiveUserAddress + "&scope=userApi.index");

            // Assert.
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        // Helpers.
        [GeneratedRegex(@"\{[^}]+\}")]
        private static partial Regex RouteParameterRegex();

        private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string path, string? token)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative));
            if (token is not null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            return await client.SendAsync(request, TestContext.Current.CancellationToken);
        }

        private static async Task<WebApplication> StartApiAsync()
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders(); //dozens of requests, each one logged

            //the authorization of the host, over a stand-in for its bearer authentication
            builder.Services.AddAuthentication(CommonConsts.UserAuthenticationJwtScheme)
                .AddScheme<AuthenticationSchemeOptions, ClaimsTokenAuthenticationHandler>(
                    CommonConsts.UserAuthenticationJwtScheme, null);
            builder.Services.AddIndexAuthorization();

            //what the requirement handlers read: the claims of the caller, and the users of the shared db
            var userServiceMock = new Mock<IUserService>();
            userServiceMock.Setup(s => s.TryFindUserSharedInfoByAddressAsync(It.IsAny<EthAddress>()))
                .ReturnsAsync((EthAddress address) =>
                {
                    var sharedInfoMock = new Mock<UserSharedInfo>();
                    sharedInfoMock.Setup(i => i.LockoutEnabled).Returns(address == BannedUserAddress);
                    sharedInfoMock.Setup(i => i.LockoutEnd).Returns(DateTimeOffset.MaxValue);
                    return sharedInfoMock.Object;
                });
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddSingleton(Mock.Of<IDiscoveryDocumentService>());
            builder.Services.AddScoped<IEthernaOpenIdConnectClient, EthernaOpenIdConnectClient>();
            builder.Services.AddSingleton(userServiceMock.Object);

            //the routes ask for their handler to be registered, but no call reaches it
            builder.Services.AddScoped<IIndexApiHandler>(_ => throw new UnreachableException());

            var app = builder.Build();
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();

            //a call the authorization admits ends here, before the handler of its route
            app.Run(context =>
            {
                context.Response.StatusCode = context.GetEndpoint() is null ?
                    StatusCodes.Status404NotFound :
                    StatusCodes.Status200OK;
                return Task.CompletedTask;
            });
            app.MapIndexApi();

            await app.StartAsync(TestContext.Current.CancellationToken);
            return app;
        }
    }
}
