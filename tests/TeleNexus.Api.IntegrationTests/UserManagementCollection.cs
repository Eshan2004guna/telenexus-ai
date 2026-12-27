using Xunit;

namespace TeleNexus.Api.IntegrationTests;

[CollectionDefinition(
    "UserManagement",
    DisableParallelization = true)]
public sealed class UserManagementCollection :
    ICollectionFixture<UserManagementFactory>
{
}
