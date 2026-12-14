import { expect, test } from '@playwright/test';

test('role overview shows distinct policy codes and filters by either code', async ({ page }) => {
  const roles = [
    { id: '1', name: 'Forretningsfører', code: 'forretningsforer', legacyRoleCode: 'ffør' },
    { id: '2', name: 'Utfyller/Innsender', code: 'utinn', legacyRoleCode: null },
    { id: '3', name: 'Testrolle', code: 'test', legacyRoleCode: 'TEST' },
  ];
  await page.route('**/api/**', async (route) => {
    const path = new URL(route.request().url()).pathname;
    await route.fulfill({ json: path.endsWith('/info/roles') ? roles : path.endsWith('/orgs') ? { orgs: {} } : [] });
  });
  await page.goto('/roles');

  const manager = page.getByRole('link', { name: /Forretningsfører/ });
  await expect(manager.locator('code')).toHaveText(['forretningsforer', 'FFØR']);
  await expect(manager).toHaveAttribute('href', '/role/1');
  await expect(page.getByRole('link', { name: /Utfyller/ }).locator('code')).toHaveText(['utinn']);
  await expect(page.getByRole('link', { name: /Testrolle/ }).locator('code')).toHaveText(['test']);

  await page.setViewportSize({ width: 360, height: 800 });
  const filter = page.getByRole('textbox', { name: /Filtrer roller/ });
  for (const query of ['FFØR', 'forretningsforer']) {
    await filter.fill(query);
    await expect(manager.getByText('FFØR', { exact: true })).toBeVisible();
    await expect(page.getByRole('link', { name: /Utfyller/ })).toHaveCount(0);
  }
});
