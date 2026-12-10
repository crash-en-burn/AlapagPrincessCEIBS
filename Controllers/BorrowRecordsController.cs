using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using InventoryMvcApp.Data;
using InventoryMvcApp.Models;

namespace InventoryMvcApp.Controllers;

public class BorrowRecordsController : Controller
{
    private readonly InventoryDbContext _context;

    public BorrowRecordsController(InventoryDbContext context) => _context = context;

    public async Task<IActionResult> Index() =>
        View(await _context.BorrowRecords
            .Include(r => r.Borrower)
            .Include(r => r.Equipment)
                .ThenInclude(e => e!.Category)
            .OrderByDescending(r => r.BorrowDate)
            .ToListAsync());

    public async Task<IActionResult> Create()
    {
        await LoadDropdownsAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Id,BorrowerId,EquipmentId,Quantity")] BorrowRecord record)
    {
        var equipment = await _context.Equipments.FindAsync(record.EquipmentId);

        if (!await _context.Borrowers.AnyAsync(b => b.Id == record.BorrowerId))
            ModelState.AddModelError("BorrowerId", "Please select a valid borrower.");

        if (equipment == null)
        {
            ModelState.AddModelError("EquipmentId", "Please select a valid equipment.");
        }
        else
        {
            if (!equipment.IsOperational)
                ModelState.AddModelError(string.Empty,
                    $"{equipment.ItemName} is under repair and cannot be borrowed.");

            if (equipment.AvailableStock < record.Quantity)
                ModelState.AddModelError(string.Empty,
                    $"Only {equipment.AvailableStock} unit(s) of {equipment.ItemName} are available.");
        }

        if (!ModelState.IsValid)
        {
            await LoadDropdownsAsync(record);
            return View(record);
        }

        // Deduct stock and save the record
        equipment!.AvailableStock -= record.Quantity;
        record.BorrowDate = DateTime.Now;
        record.IsReturned = false;

        _context.BorrowRecords.Add(record);
        await _context.SaveChangesAsync();

        TempData["Success"] = $"Borrowed {record.Quantity} unit(s) of {equipment.ItemName}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(int id)
    {
        var record = await _context.BorrowRecords
            .Include(r => r.Equipment)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (record == null) return NotFound();

        if (record.IsReturned)
        {
            TempData["Error"] = "This record has already been returned.";
            return RedirectToAction(nameof(Index));
        }

        // Restore stock and mark returned
        record.IsReturned = true;
        record.Equipment!.AvailableStock += record.Quantity;

        await _context.SaveChangesAsync();

        TempData["Success"] = $"Returned {record.Quantity} unit(s) of {record.Equipment.ItemName}.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var record = await _context.BorrowRecords
            .Include(r => r.Borrower)
            .Include(r => r.Equipment)
            .FirstOrDefaultAsync(r => r.Id == id);

        return record == null ? NotFound() : View(record);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var record = await _context.BorrowRecords.FindAsync(id);
        if (record == null) return NotFound();

        if (!record.IsReturned)
        {
            ModelState.AddModelError(string.Empty,
                "Cannot delete a record that is still borrowed. Return the item first.");
            var loaded = await _context.BorrowRecords
                .Include(r => r.Borrower)
                .Include(r => r.Equipment)
                .FirstAsync(r => r.Id == id);
            return View("Delete", loaded);
        }

        _context.BorrowRecords.Remove(record);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadDropdownsAsync(BorrowRecord? record = null)
    {
        ViewBag.BorrowerId = new SelectList(await _context.Borrowers.ToListAsync(), "Id", "FullName", record?.BorrowerId);
        ViewBag.EquipmentId = new SelectList(await _context.Equipments.ToListAsync(), "Id", "ItemName", record?.EquipmentId);
    }
}