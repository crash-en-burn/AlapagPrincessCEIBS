using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using InventoryMvcApp.Data;
using InventoryMvcApp.Models;

namespace InventoryMvcApp.Controllers;

public class EquipmentsController : Controller
{
    private readonly InventoryDbContext _context;

    public EquipmentsController(InventoryDbContext context) => _context = context;

    // GET: Equipments?searchString=&categoryId=
    public async Task<IActionResult> Index(string? searchString, int? categoryId)
    {
        var query = _context.Equipments.Include(e => e.Category).AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchString))
        {
            query = query.Where(e => e.ItemName.Contains(searchString)
                                  || e.AssetTag.Contains(searchString));
        }

        if (categoryId.HasValue)
        {
            query = query.Where(e => e.CategoryId == categoryId.Value);
        }

        ViewBag.Categories = new SelectList(await _context.Categories.ToListAsync(), "Id", "Name", categoryId);
        ViewBag.CurrentSearch = searchString;

        return View(await query.ToListAsync());
    }

    // GET: Equipments/Create
    public async Task<IActionResult> Create()
    {
        ViewBag.CategoryId = new SelectList(await _context.Categories.ToListAsync(), "Id", "Name");
        return View();
    }

    // POST: Equipments/Create
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("Id,AssetTag,ItemName,Brand,CategoryId,UnitCost,TotalQuantity,DateAcquired,IsOperational")] Equipment equipment)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.CategoryId = new SelectList(await _context.Categories.ToListAsync(), "Id", "Name", equipment.CategoryId);
            return View(equipment);
        }

        // New equipment: every unit starts available
        equipment.AvailableStock = equipment.TotalQuantity;

        _context.Equipments.Add(equipment);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    // GET: Equipments/Edit/5
    public async Task<IActionResult> Edit(int id)
    {
        var equipment = await _context.Equipments.FindAsync(id);
        if (equipment == null) return NotFound();

        ViewBag.CategoryId = new SelectList(await _context.Categories.ToListAsync(), "Id", "Name", equipment.CategoryId);
        return View(equipment);
    }

    // POST: Equipments/Edit/5
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id,
        [Bind("Id,AssetTag,ItemName,Brand,CategoryId,UnitCost,TotalQuantity,DateAcquired,IsOperational")] Equipment equipment)
    {
        if (id != equipment.Id) return BadRequest();

        var existing = await _context.Equipments.FindAsync(id);
        if (existing == null) return NotFound();

        if (!ModelState.IsValid)
        {
            ViewBag.CategoryId = new SelectList(await _context.Categories.ToListAsync(), "Id", "Name", equipment.CategoryId);
            return View(equipment);
        }

        // Units currently out on loan
        int borrowed = existing.TotalQuantity - existing.AvailableStock;

        if (equipment.TotalQuantity < borrowed)
        {
            ModelState.AddModelError(nameof(Equipment.TotalQuantity),
                $"Total quantity cannot be lower than the {borrowed} unit(s) currently borrowed.");
            ViewBag.CategoryId = new SelectList(await _context.Categories.ToListAsync(), "Id", "Name", equipment.CategoryId);
            return View(equipment);
        }

        existing.AssetTag = equipment.AssetTag;
        existing.ItemName = equipment.ItemName;
        existing.Brand = equipment.Brand;
        existing.CategoryId = equipment.CategoryId;
        existing.UnitCost = equipment.UnitCost;
        existing.TotalQuantity = equipment.TotalQuantity;
        existing.AvailableStock = equipment.TotalQuantity - borrowed;
        existing.DateAcquired = equipment.DateAcquired;
        existing.IsOperational = equipment.IsOperational;

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    // GET: Equipments/Delete/5
    public async Task<IActionResult> Delete(int id)
    {
        var equipment = await _context.Equipments
            .Include(e => e.Category)
            .FirstOrDefaultAsync(e => e.Id == id);

        return equipment == null ? NotFound() : View(equipment);
    }

    // POST: Equipments/Delete/5
    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var equipment = await _context.Equipments
            .Include(e => e.BorrowRecords)
            .FirstOrDefaultAsync(e => e.Id == id);

        if (equipment == null) return NotFound();

        if (equipment.BorrowRecords.Any())
        {
            ModelState.AddModelError(string.Empty,
                "Cannot delete this equipment because it has borrow records. Remove those records first.");
            return View("Delete", equipment);
        }

        _context.Equipments.Remove(equipment);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}