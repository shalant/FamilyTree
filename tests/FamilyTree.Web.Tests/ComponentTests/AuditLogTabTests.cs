using Bunit;
using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Shared;
using FamilyTree.Web.Modules.Admin.Components;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

public class AuditLogTabTests : ComponentTestBase
{
    private static readonly Guid Person = Guid.NewGuid();

    private sealed class Audit : IAdminAuditService
    {
        public Task<ServiceResponse<List<AuditLog>>> GetAllAuditLogsAsync(int limit = 500, CancellationToken ct = default)
            => Task.FromResult(ServiceResponse<List<AuditLog>>.Ok([new AuditLog
            {
                Action = "Update", EntityType = "Person", EntityId = Person,
                Timestamp = new DateTime(2026, 11, 29, 3, 44, 0),
                OldValue = """{"Ada Byron: BirthDate":"1815-12-10"}""",
                NewValue = """{"Ada Byron: BirthDate":"1815-12-11"}""",
            }]));

        public Task<ServiceResponse<Dictionary<Guid, string>>> GetSubjectNamesAsync(
            IReadOnlyCollection<AuditLog> logs, CancellationToken ct = default)
            => Task.FromResult(ServiceResponse<Dictionary<Guid, string>>.Ok(new() { [Person] = "Ada Byron" }));
    }

    private sealed class Users : IAdminUserService
    {
        public Task<ServiceResponse<List<AdminUserDto>>> GetAllUsersAsync(CancellationToken ct = default)
            => Task.FromResult(ServiceResponse<List<AdminUserDto>>.Ok([]));
        public Task<ServiceResponse<List<AdminInviteDto>>> GetPendingInvitesAsync(CancellationToken ct = default)
            => throw new NotImplementedException();
        public Task<ServiceResponse<List<AdminPasswordResetDto>>> GetPendingPasswordResetsAsync(CancellationToken ct = default)
            => throw new NotImplementedException();
        public Task<ServiceResponse<List<FamilyTree.Shared.DTOs.Person.PersonDto>>> GetPeopleAsync(CancellationToken ct = default)
            => throw new NotImplementedException();
        public Task<ServiceResponse> CancelInviteAsync(Guid inviteId, CancellationToken ct = default)
            => throw new NotImplementedException();
        public Task<ServiceResponse> DismissPasswordResetAsync(Guid resetId, CancellationToken ct = default)
            => throw new NotImplementedException();
        public Task<ServiceResponse> SetRoleAsync(Guid userId, FamilyTree.Shared.Enums.UserRole role, CancellationToken ct = default)
            => throw new NotImplementedException();
    }

    [Fact]
    [Trait("Category", "Regression")]
    public void ShowsTheViewersTime_AndWhoWasChanged()
    {
        Services.AddSingleton<IAdminAuditService>(new Audit());
        Services.AddSingleton<IAdminUserService>(new Users());
        JSInterop.Setup<string?>("ftTimeZone").SetResult("America/Chicago");
        RenderComponent<MudPopoverProvider>();

        var cut = RenderComponent<AuditLogTab>();

        cut.Markup.Should().Contain("Nov 28, 2026 9:44 PM").And.Contain("Ada Byron")
            .And.Contain("times are your local time");
    }

    [Fact]
    public void ShowsWhatAnEditChanged()
    {
        Services.AddSingleton<IAdminAuditService>(new Audit());
        Services.AddSingleton<IAdminUserService>(new Users());
        JSInterop.Setup<string?>("ftTimeZone").SetResult("America/Chicago");
        RenderComponent<MudPopoverProvider>();

        var cut = RenderComponent<AuditLogTab>();

        cut.Find(".ft-audit-change").TextContent.Should().Be("Ada Byron: BirthDate: 1815-12-10 → 1815-12-11");
    }
}
