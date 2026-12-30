import { expect, type Page, test } from '@playwright/test';
import { expectAccessible, expectNothingCut } from './checks';

test.use({ locale: 'en-US', viewport: { width: 960, height: 640 } });

const title = (page: Page) => page.getByRole('heading', { level: 1 });
const button = (page: Page, name: string) => page.getByRole('button', { name, exact: true });

async function open(page: Page, scenario: string, more = '') {
  await page.goto(`/?trouble=${scenario}${more}`);
  await page.getByRole('button', { name: 'It won’t print' }).click();
  await expect(title(page)).toHaveText('It won’t print');
}

/** The screen as it is, for a person to look at, then what no screen may get wrong. */
async function check(page: Page, name: string) {
  const folder = process.env.APP_SCREENSHOTS;
  if (folder) await page.screenshot({ path: `${folder}/trouble-${name}.png`, fullPage: true });
  await expectNothingCut(page);
  await expectAccessible(page);
}

const causes = {
  noNetwork: 'This PC is not connected to any network.',
  off: 'It seems to be off or out of Wi-Fi range.',
  serviceStopped: 'Without this service, other programs cannot print.',
  paused: 'Windows is holding the documents.',
  blocked: 'Windows cannot print a document, and the others are waiting.',
  blockedAlone: 'Repairing removes this unnamed document from the queue',
  stuck: 'A document that Windows is deleting is holding up the others.',
  offline: 'The printer responds, but Windows keeps its documents.',
  held: 'Windows is keeping a document: it thinks the printer is offline or out of paper.',
  pausedDocument: 'A document is paused in Windows.',
  oldAddress: 'Windows sends documents to an address where nothing responds.',
};

for (const [scenario, text] of Object.entries(causes)) {
  test(`the cause is told: ${scenario}`, async ({ page }) => {
    await open(page, scenario);
    await expect(page.locator('.message').filter({ hasText: text })).toBeVisible();
    await check(page, scenario);
  });
}

test('the search shows where it is, and can be stopped', async ({ page }) => {
  await open(page, 'looking');
  await expect(page.getByText('Looking for the printer')).toBeVisible();
  await check(page, 'looking');
  await button(page, 'Stop').click();
  await expect(title(page)).not.toHaveText('It won’t print');
});

test('the queue is shown before the document is removed, then it is fixed', async ({ page }) => {
  await open(page, 'blocked');
  await expect(page.getByText('Repairing removes “Water bill.pdf” from the queue “HP Officejet 5740 (office)”. The 2 other documents will then print.')).toBeVisible();
  await button(page, 'See the queue').click();
  await expect(page.getByText('Train ticket.pdf')).toBeVisible();
  await check(page, 'queue');
  await button(page, 'Repair').click();
  await expect(title(page)).toHaveText('It is fixed');
  await expect(page.getByText('Your 2 documents are waiting their turn.')).toBeVisible();
  await expect(button(page, 'Undo the repair')).toHaveCount(0);
  await check(page, 'fixed');
});

test('a queue set going again can be paused again', async ({ page }) => {
  await open(page, 'paused');
  await button(page, 'Repair').click();
  await expect(title(page)).toHaveText('It is fixed');
  await check(page, 'fixed-undo');
  await button(page, 'Undo the repair').click();
  await expect(page.getByText('Windows is holding the documents.')).toBeVisible();
});

test('a refused repair says who can help', async ({ page }) => {
  await open(page, 'refused');
  await button(page, 'Repair').click();
  await expect(page.getByText('Windows refused this change.')).toBeVisible();
  await expect(button(page, 'Repair')).toHaveCount(0);
  await expect(button(page, 'Search again')).toBeInViewport({ ratio: 1 });
  await check(page, 'refused');
});

test('a repair that Windows has not answered is not said to have failed', async ({ page }) => {
  await open(page, 'late');
  await expect(page.getByText('Your document will then print.')).toBeVisible();
  await button(page, 'Repair').click();
  await expect(page.getByText('It may still make this change.')).toBeVisible();
  await check(page, 'late');
});

test('a message of the printer leads to what to do', async ({ page }) => {
  await open(page, 'message', '&printers=paperJam');
  await check(page, 'message');
  await button(page, 'See how').click();
  await expect(title(page)).toHaveText('Remove the jammed paper');
});

for (const [scenario, text] of Object.entries({ '': 'Everything looks fine on our side.', notInSystem: 'other programs do not see it', unread: 'Windows did not answer.', untold: 'The printer does not tell how it is.', waiting: 'A document is still waiting', moved: 'We found it again.' })) {
  test(`nothing found: ${scenario || 'all is well'}`, async ({ page }) => {
    await open(page, scenario);
    await expect(page.getByText(text).first()).toBeVisible();
    await expect(button(page, 'Copy the summary')).toBeInViewport({ ratio: 1 });
    await check(page, scenario || 'nothing');
  });
}

test('a report opens in the browser, or the user is told', async ({ page }) => {
  await open(page, '');
  await button(page, 'Report on GitHub').click();
  await expect(page.getByText('The browser did not open.')).toHaveCount(0);
  await open(page, 'noBrowser');
  await button(page, 'Report on GitHub').click();
  await expect(page.getByText('The browser did not open.')).toBeVisible();
  await check(page, 'noBrowser');
});

test.describe('in French', () => {
  test.use({ locale: 'fr-FR' });
  test('the longest texts fit', async ({ page }) => {
    await page.goto('/?trouble=oldAddress');
    await page.getByRole('button', { name: 'Ça n’imprime plus' }).click();
    await expect(page.getByText('Rien ne répond à l’adresse utilisée par Windows')).toBeVisible();
    await check(page, 'fr-oldAddress');
  });
});
