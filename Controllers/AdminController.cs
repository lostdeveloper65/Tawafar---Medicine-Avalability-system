using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Tawafar_v1.Data;
using Tawafar_v1.Models;
using Tawafar_v1.Services;
using Tawafar_v1.ViewModels;

namespace Tawafar_v1.Controllers;

[Authorize(Roles = DbSeeder.Roles.Admin)]
public class AdminController(
    IAdminService adminService,
    UserManager<ApplicationUser> userManager) : Controller
{
    private readonly IAdminService _adminService = adminService;
    private readonly UserManager<ApplicationUser> _userManager = userManager;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var viewModel = await _adminService.GetOverviewAsync(cancellationToken);
        return View(viewModel);
    }

    [HttpGet]
    public async Task<IActionResult> Pharmacies(
        VerificationStatus? status,
        CancellationToken cancellationToken)
    {
        var viewModel = await _adminService.GetPharmaciesAsync(status, cancellationToken);
        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdatePharmacyStatus(UpdatePharmacyStatusInputViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            TempData["Error"] = GetFirstModelError() ?? "Please provide a valid reason note.";
            return RedirectToAction(nameof(Pharmacies), new { status = model.ReturnFilter });
        }

        var email = user.Email ?? user.UserName ?? string.Empty;
        var result = await _adminService.UpdatePharmacyStatusAsync(
            model.PharmacyId,
            model.TargetStatus,
            model.Reason,
            user.Id,
            email);

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not update pharmacy status.";
        }
        else
        {
            TempData["Success"] =
                $"Pharmacy '{result.Data!.Name}' status updated to {result.Data.VerificationStatus} and logged.";
        }

        return RedirectToAction(nameof(Pharmacies), new { status = model.ReturnFilter });
    }

    [HttpGet]
    public async Task<IActionResult> Incidents(
        IncidentState? state,
        CancellationToken cancellationToken)
    {
        var viewModel = await _adminService.GetIncidentsAsync(state, cancellationToken);
        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResolveIncident(ResolveIncidentInputViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            TempData["Error"] = GetFirstModelError() ?? "Please provide a valid reason note.";
            return RedirectToAction(nameof(Incidents), new { state = model.ReturnFilter });
        }

        var email = user.Email ?? user.UserName ?? string.Empty;
        var result = await _adminService.ResolveOrDismissIncidentAsync(
            model.IncidentId,
            model.TargetState,
            model.Reason,
            user.Id,
            email);

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not update incident.";
        }
        else
        {
            TempData["Success"] =
                $"Incident #{result.Data!.Id} marked as {result.Data.State} and recorded in the audit log.";
        }

        return RedirectToAction(nameof(Incidents), new { state = model.ReturnFilter });
    }

    [HttpGet]
    public async Task<IActionResult> Medicines(
        string? searchTerm,
        bool? activeFilter,
        CancellationToken cancellationToken)
    {
        var viewModel = await _adminService.GetMedicinesAsync(searchTerm, activeFilter, cancellationToken);
        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddMedicine(AddMedicineInputViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            TempData["Error"] = GetFirstModelError() ?? "Please complete all required medicine fields.";
            return RedirectToAction(nameof(Medicines));
        }

        var email = user.Email ?? user.UserName ?? string.Empty;
        var result = await _adminService.AddMedicineAsync(model, user.Id, email);

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not add medicine.";
        }
        else
        {
            TempData["Success"] = $"Added '{result.Data!.NameEn}' ({result.Data.Strength}) to the catalog.";
        }

        return RedirectToAction(nameof(Medicines));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleMedicineStatus(
        int medicineId,
        string? searchTerm,
        bool? activeFilter)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var email = user.Email ?? user.UserName ?? string.Empty;
        var result = await _adminService.ToggleMedicineStatusAsync(medicineId, user.Id, email);

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not toggle medicine status.";
        }
        else
        {
            var stateLabel = result.Data!.IsActive ? "activated" : "deactivated";
            TempData["Success"] = $"Medicine '{result.Data.NameEn}' was {stateLabel} and logged.";
        }

        return RedirectToAction(nameof(Medicines), new { searchTerm, activeFilter });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewAndApproveMedicine(ReviewAndApproveMedicineInputViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            TempData["Error"] = GetFirstModelError() ?? "Please verify the Arabic name, category, and regulatory classification.";
            return RedirectToAction(nameof(Medicines), new { searchTerm = model.SearchTerm, activeFilter = model.ActiveFilter });
        }

        var email = user.Email ?? user.UserName ?? string.Empty;
        var result = await _adminService.ReviewAndApproveMedicineAsync(model, user.Id, email);

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not approve medicine.";
        }
        else
        {
            TempData["Success"] =
                $"Approved and published '{result.Data!.NameEn}' ({result.Data.Strength}) as {result.Data.PrescriptionType.ToDisplayName()}.";
        }

        return RedirectToAction(nameof(Medicines), new { searchTerm = model.SearchTerm, activeFilter = model.ActiveFilter });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateMedicineRegulatoryClass(UpdateMedicineRegulatoryClassInputViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            TempData["Error"] = GetFirstModelError() ?? "Please select a valid regulatory classification.";
            return RedirectToAction(nameof(Medicines), new { searchTerm = model.SearchTerm, activeFilter = model.ActiveFilter });
        }

        var email = user.Email ?? user.UserName ?? string.Empty;
        var result = await _adminService.UpdateMedicineRegulatoryClassAsync(model, user.Id, email);

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not update regulatory classification.";
        }
        else
        {
            TempData["Success"] =
                $"Updated regulatory classification for '{result.Data!.NameEn}' ({result.Data.Strength}) to {result.Data.PrescriptionType.ToDisplayName()}.";
        }

        return RedirectToAction(nameof(Medicines), new { searchTerm = model.SearchTerm, activeFilter = model.ActiveFilter });
    }

    [HttpGet]
    public async Task<IActionResult> AuditLogs(
        int page = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var viewModel = await _adminService.GetAuditLogsAsync(page, pageSize, cancellationToken);
        return View(viewModel);
    }

    private string? GetFirstModelError() => ModelState.Values
        .SelectMany(v => v.Errors)
        .Select(e => e.ErrorMessage)
        .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m));
}
