import { expect, Page, test } from '@playwright/test';

/**
 * Patient journey: register -> book the first free slot with a doctor -> see it under
 * "My appointments" -> reschedule it -> cancel it.
 */
test.describe('patient booking journey', () => {
  const unique = Date.now().toString(36);
  const patient = {
    name: 'Mariam Odeh',
    email: `mariam.${unique}@example.test`,
    password: 'Journey123!',
  };

  async function pickFirstDayWithFreeSlots(page: Page): Promise<string> {
    // Walk forward through the enabled calendar days until one has free slots.
    for (let attempt = 0; attempt < 3; attempt++) {
      const days = page.locator('mat-calendar .mat-calendar-body-cell:not(.mat-calendar-body-disabled)');
      const count = await days.count();
      for (let i = 0; i < count; i++) {
        await days.nth(i).click();
        const firstSlot = page.locator('mat-chip-option').first();
        const noSlots = page.getByText(/No free slots on/);
        await expect(firstSlot.or(noSlots)).toBeVisible();
        if (await firstSlot.isVisible()) {
          const time = (await firstSlot.innerText()).trim();
          await firstSlot.click();
          return time;
        }
      }
      await page.getByRole('button', { name: 'Next month' }).click();
    }
    throw new Error('No free slots found in the next three months - is the demo schedule seeded?');
  }

  test('a new patient books, reschedules and cancels an appointment', async ({ page }) => {
    // Register
    await page.goto('/register');
    await page.getByLabel('Full name').fill(patient.name);
    await page.getByLabel('Email').fill(patient.email);
    await page.getByLabel('Password', { exact: true }).fill(patient.password);
    await page.getByLabel('Confirm password').fill(patient.password);
    await page.getByRole('button', { name: 'Create account' }).click();
    await expect(page.getByText(patient.name)).toBeVisible();

    // Book: specialty -> doctor -> day/slot -> confirm
    await page.goto('/patient/book');
    await page.locator('button.tile:not([disabled])').first().click();
    // Doctor tiles carry the "person" icon; specialty tiles stay in the DOM on the (now hidden) first step.
    const doctor = page.locator('button.tile', { has: page.locator('mat-icon', { hasText: /^person$/ }) }).first();
    const doctorName = (await doctor.locator('.tile-title').innerText()).trim();
    await doctor.click();

    const time = await pickFirstDayWithFreeSlots(page);
    await page.getByRole('button', { name: 'Continue' }).click();
    await page.getByLabel('Reason for visit (optional)').fill('Annual check-up');
    await page.getByRole('button', { name: 'Confirm booking' }).click();

    // My appointments
    await expect(page).toHaveURL(/\/patient\/appointments$/);
    // Cancelled visits stay listed (greyed out), so look at the active card only.
    const active = () => page.locator('mat-card.item:not(.cancelled)', { hasText: doctorName });
    const card = active();
    await expect(card).toContainText(time);
    await expect(card).toContainText('Annual check-up');
    await expect(card).toContainText('Scheduled');

    // Reschedule to another free slot
    await card.getByRole('button', { name: 'Reschedule' }).click();
    const dialog = page.locator('mat-dialog-container');
    await expect(dialog).toBeVisible();
    // The dialog opens on the current day; any listed chip is another free slot with the same doctor.
    const newSlot = dialog.locator('mat-chip-option').first();
    await expect(newSlot).toBeVisible();
    const newTime = (await newSlot.innerText()).trim();
    await newSlot.click();
    await dialog.getByRole('button', { name: 'Move appointment' }).click();
    await expect(dialog).toBeHidden();
    await expect(active()).toContainText(newTime);
    await expect(page.locator('mat-card.item.cancelled', { hasText: doctorName })).toContainText(time);

    // Cancel
    await active().getByRole('button', { name: 'Cancel' }).click();
    await page.locator('mat-dialog-container').getByRole('button', { name: /Cancel appointment/ }).click();
    await expect(active()).toHaveCount(0);
    await expect(page.locator('mat-card.item.cancelled', { hasText: doctorName })).toHaveCount(2);
  });
});
