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
using Etherna.EthernaIndex.Configs;
using Etherna.EthernaIndex.Configs.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace Etherna.EthernaIndex.Extensions
{
    public static class ServiceCollectionExtensions
    {
        // Methods.
        /// <summary>
        /// Registers the authorization of the host: the default policy, the policies named by
        /// <see cref="CommonConsts"/> and the handlers of their requirements.
        /// </summary>
        public static IServiceCollection AddIndexAuthorization(this IServiceCollection services)
        {
            ArgumentNullException.ThrowIfNull(services);

            //policy and requirements
            services.AddAuthorization(options =>
            {
                //default policy
                options.DefaultPolicy = new AuthorizationPolicy(
                    [
                        new DenyAnonymousAuthorizationRequirement(),
                        new DenyBannedAuthorizationRequirement()
                    ],
                    []);

                //other policies
                options.AddPolicy(CommonConsts.RequireAdministratorRolePolicy,
                    policy =>
                    {
                        policy.RequireAuthenticatedUser();
                        policy.AddRequirements(new DenyBannedAuthorizationRequirement());
                        policy.AddRequirements(new RequireRoleAuthorizationRequirement(
                            CommonConsts.AdministratorRoleName));
                    });

                options.AddPolicy(CommonConsts.RequireSuperModeratorRolePolicy,
                    policy =>
                    {
                        policy.RequireAuthenticatedUser();
                        policy.AddRequirements(new DenyBannedAuthorizationRequirement());
                        policy.AddRequirements(new RequireRoleAuthorizationRequirement(
                            CommonConsts.AdministratorRoleName));
                    });

                options.AddPolicy(CommonConsts.UserInteractApiScopePolicy, policy =>
                {
                    policy.AuthenticationSchemes = [CommonConsts.UserAuthenticationJwtScheme];
                    policy.RequireAuthenticatedUser();
                    policy.RequireClaim("scope", EthernaScopes.UserApiIndex);
                    policy.AddRequirements(new DenyBannedAuthorizationRequirement());
                });
            });

            //requirement handlers
            services.AddScoped<IAuthorizationHandler, DenyBannedAuthorizationHandler>();
            services.AddScoped<IAuthorizationHandler, RequireRoleAuthorizationHandler>();

            return services;
        }
    }
}
