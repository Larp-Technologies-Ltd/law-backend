#!/usr/bin/env bash
set -euo pipefail

dotnet new webapi -n Law.Api -o src/Law.Api --no-openapi
dotnet new classlib -n Law.Application -o src/Law.Application
dotnet new classlib -n Law.Domain -o src/Law.Domain
dotnet new classlib -n Law.Infrastructure -o src/Law.Infrastructure

dotnet new xunit -n Law.Api.IntegrationTests -o tests/Law.Api.IntegrationTests
dotnet new xunit -n Law.Application.UnitTests -o tests/Law.Application.UnitTests
dotnet new xunit -n Law.Domain.UnitTests -o tests/Law.Domain.UnitTests

rm -f src/Law.Application/Class1.cs \
      src/Law.Domain/Class1.cs \
      src/Law.Infrastructure/Class1.cs \
      tests/Law.Api.IntegrationTests/UnitTest1.cs \
      tests/Law.Application.UnitTests/UnitTest1.cs \
      tests/Law.Domain.UnitTests/UnitTest1.cs

dotnet add src/Law.Application/Law.Application.csproj reference src/Law.Domain/Law.Domain.csproj

dotnet add src/Law.Infrastructure/Law.Infrastructure.csproj reference src/Law.Application/Law.Application.csproj
dotnet add src/Law.Infrastructure/Law.Infrastructure.csproj reference src/Law.Domain/Law.Domain.csproj

dotnet add src/Law.Api/Law.Api.csproj reference src/Law.Infrastructure/Law.Infrastructure.csproj
dotnet add src/Law.Api/Law.Api.csproj reference src/Law.Application/Law.Application.csproj

dotnet add tests/Law.Domain.UnitTests/Law.Domain.UnitTests.csproj reference src/Law.Domain/Law.Domain.csproj
dotnet add tests/Law.Application.UnitTests/Law.Application.UnitTests.csproj reference src/Law.Application/Law.Application.csproj
dotnet add tests/Law.Application.UnitTests/Law.Application.UnitTests.csproj reference src/Law.Domain/Law.Domain.csproj
dotnet add tests/Law.Api.IntegrationTests/Law.Api.IntegrationTests.csproj reference src/Law.Api/Law.Api.csproj


cat << 'EOF' > Law.slnx
<Solution>
  <Folder Name="/src/">
    <Project Path="src/Law.Api/Law.Api.csproj" />
    <Project Path="src/Law.Application/Law.Application.csproj" />
    <Project Path="src/Law.Domain/Law.Domain.csproj" />
    <Project Path="src/Law.Infrastructure/Law.Infrastructure.csproj" />
  </Folder>
  <Folder Name="/Tests/">
    <Project Path="tests/Law.Api.IntegrationTests/Law.Api.IntegrationTests.csproj" />
    <Project Path="tests/Law.Application.UnitTests/Law.Application.UnitTests.csproj" />
    <Project Path="tests/Law.Domain.UnitTests/Law.Domain.UnitTests.csproj" />
  </Folder>
</Solution>
EOF

mkdir -p src/Law.Api/Controllers src/Law.Api/Middleware

mkdir -p src/Law.Application/AIGateway \
         src/Law.Application/Compare \
         src/Law.Application/Interfaces \
         src/Law.Application/Library \
         src/Law.Application/Search


mkdir -p src/Law.Domain/Entities \
         src/Law.Domain/Enums \
         src/Law.Domain/ValueObjects

touch src/Law.Domain/Entities/Country.cs
touch src/Law.Domain/Entities/GlossaryTerm.cs
touch src/Law.Domain/Entities/LegalDocument.cs
touch src/Law.Domain/Entities/SourceCitation.cs
touch src/Law.Domain/Entities/Topic.cs
touch src/Law.Domain/ValueObjects/LegalAnswer.cs

mkdir -p src/Law.Infrastructure/AI \
         src/Law.Infrastructure/ExternalSearch \
         src/Law.Infrastructure/Persistence

cat << 'EOF' > src/Law.Application/DependencyInjection.cs
using Microsoft.Extensions.DependencyInjection;

namespace Law.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        return services;
    }
}
EOF

cat << 'EOF' > src/Law.Infrastructure/DependencyInjection.cs
using Microsoft.Extensions.DependencyInjection;

namespace Law.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        return services;
    }
}
EOF

dotnet restore Law.slnx -p:AllowMissingPrunePackageData=true
