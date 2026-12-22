using org.g14.Configurino.Application.Config.RegisterKeys;
using org.g14.Configurino.Application.Nodes;
using org.g14.Configurino.Domain.ConfigTree;
using org.g14.Configurino.Domain.ConfigTree.Changes;
using org.g14.Configurino.Domain.ConfigTree.Config;
using org.g14.Configurino.Domain.ConfigTree.Nodes;
using org.g14.Configurino.Domain.Exceptions;
using org.g14.Configurino.Domain.Repositories;

namespace org.g14.Configurino.Application.Tests.Config;

public class RegisterKeysTests
{
    private static RegisterKeysCommand Declare(params KeyRegistration[] keys) =>
        new(World.Billing, keys, World.Client);

    [Fact]
    public async Task Registering_keys_logs_the_registration()
    {
        var world = await World.WithBillingNode();

        await world.RegisterKeys.Handle(Declare(World.Declare("timeout", ValueKind.Integer)));

        Assert.Single(world.Store.AllChanges, entry => entry.Reason == ChangeReason.Registration);
    }

    [Fact]
    public async Task Registering_the_same_keys_again_changes_nothing()
    {
        var world = await World.WithBillingNode();
        RegisterKeysCommand command = Declare(World.Declare("timeout", ValueKind.Integer));
        int version = await world.RegisterKeys.Handle(command);
        int changesBefore = world.Store.AllChanges.Count;

        int versionAgain = await world.RegisterKeys.Handle(command);

        Assert.Equal(version, versionAgain);
        Assert.Equal(changesBefore, world.Store.AllChanges.Count);
    }

    [Fact]
    public async Task Registering_on_a_config_node_that_does_not_exist_fails_instead_of_creating_it()
    {
        var world = await World.WithBillingNode();

        await Assert.ThrowsAsync<ConfigNodeNotFoundException>(() =>
            world.RegisterKeys.Handle(
                new RegisterKeysCommand(
                    World.Path("/prod/ghost"),
                    [World.Declare("timeout", ValueKind.Integer)],
                    World.Client)));
    }

    private static RegisterKeysHandler HandlerOver(World world, IConfigNodeRepository repository) =>
        new(
            new NodeLocator(world.Store, world.Store, repository),
            world.Guard,
            repository,
            world.NodeChanges,
            world.Store,
            world.Time);
}
