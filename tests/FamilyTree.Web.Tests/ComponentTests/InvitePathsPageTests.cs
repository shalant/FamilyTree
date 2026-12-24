using FamilyTree.Web.Modules.Pages;
using Microsoft.AspNetCore.Authorization;
using System.Reflection;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

public class InvitePathsPageTests
{
    [Fact]
    public void OnlyAdminsEditorsAndTheSuperUserCanOpenIt()
    {
        var roles = typeof(InvitePaths).GetCustomAttributes<AuthorizeAttribute>()
            .Select(a => a.Roles).Where(r => r is not null).ToList();

        Assert.Equal("Admin,Editor,SuperUser", Assert.Single(roles));
    }
}
