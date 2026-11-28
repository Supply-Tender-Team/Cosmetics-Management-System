using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TenderSystem.Data.Entities.Contact;
using TenderSystem.ViewModels.Contact;
using TenderSystem.Services.Audit;

namespace TenderSystem.Controllers;

// OWNER: Abdallah (Contact Us)
public partial class HomeController
{
    [AllowAnonymous]
    [HttpGet, HttpHead]
    public IActionResult ContactBackgroundFilm([FromServices] IWebHostEnvironment environment) =>
        PlayFilm(environment, "contact-background.mp4");

    // GET: shows the empty contact form. Anyone can open it, even without signing in.
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Contact()
    {
        return View(new ContactFormViewModel());
    }

    // POST: receives the form and saves the message.
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Contact(ContactFormViewModel model, [FromServices] AuditService audit)
    {
        // Step 1: clean the text the visitor typed.
        model.FullName = model.FullName?.Trim() ?? "";
        model.Email = model.Email?.Trim() ?? "";
        model.Subject = model.Subject?.Trim() ?? "";
        model.Message = model.Message?.Trim() ?? "";

        // Step 2: validate on the server.
        if (string.IsNullOrWhiteSpace(model.FullName)) ModelState.AddModelError(nameof(model.FullName), "Enter your name.");
        if (string.IsNullOrWhiteSpace(model.Subject)) ModelState.AddModelError(nameof(model.Subject), "Enter a subject.");
        if (string.IsNullOrWhiteSpace(model.Message)) ModelState.AddModelError(nameof(model.Message), "Enter a message.");

        // "Website" is a hidden trap field. People never see it, but spam robots fill it in, so we reject the message.
        if (!string.IsNullOrEmpty(model.Website)) ModelState.AddModelError("", "The message could not be submitted.");

        if (!ModelState.IsValid) return View(model);

        // Step 3: save the message, write the audit entry and show the success message on the next page load.
        var message = new ContactMessage
        {
            FullName = model.FullName,
            Email = model.Email,
            Subject = model.Subject,
            Message = model.Message,
            CreatedAt = DateTime.UtcNow
        };
        _db.ContactMessages.Add(message);

        try
        {
            await _db.SaveChangesAsync();
            await audit.LogAsync("Submitted", "ContactMessage", message.Id.ToString(), "Contact request submitted.");
            TempData["ContactSuccess"] = "Your message was received. Thank you for contacting us.";
            return RedirectToAction(nameof(Contact));
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError("", "We could not save your message. Please try again later.");
            return View(model);
        }
    }
}
