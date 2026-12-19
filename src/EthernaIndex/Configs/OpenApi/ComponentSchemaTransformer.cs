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

using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.EthernaIndex.Configs.OpenApi
{
    /// <summary>
    /// Keeps out of the component of a type what belongs to the property referencing it.
    ///
    /// The built-in generator (Microsoft.AspNetCore.OpenApi) builds the component of a type from the first property
    /// using it, with what the property says of itself:
    /// - its <see cref="ObsoleteAttribute"/> deprecates the type for every other property. The reference written by the
    ///   obsolete property keeps its own mark;
    /// - a nullable enum adds null to the values of the component. A nullable property is already described as one of null
    ///   and the component, so null would match both: the document is not valid, and NSwag writes an empty class in place
    ///   of the enum.
    /// </summary>
    public sealed class ComponentSchemaTransformer : IOpenApiSchemaTransformer
    {
        public Task TransformAsync(
            OpenApiSchema schema,
            OpenApiSchemaTransformerContext context,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(schema);
            ArgumentNullException.ThrowIfNull(context);

            //an inline schema is only of the property
            if (OpenApiOptions.CreateDefaultSchemaReferenceId(context.JsonTypeInfo) is null)
                return Task.CompletedTask;

            var type = Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) ?? context.JsonTypeInfo.Type;
            schema.Deprecated = type.IsDefined(typeof(ObsoleteAttribute), false);
            schema.Enum = schema.Enum?.Where(value => value is not null && !value.IsJsonNullSentinel()).ToList();

            return Task.CompletedTask;
        }
    }
}
