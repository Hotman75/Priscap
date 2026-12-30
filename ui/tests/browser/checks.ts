import AxeBuilder from '@axe-core/playwright';
import { expect, type Page } from '@playwright/test';

export async function expectNothingCut(page: Page) {
  const cut = await page.evaluate(() => {
    const wide = [document.documentElement, ...document.querySelectorAll('main, .message, .top-bar, .top-bar-tab, .preferences, .segment-option, .home-printer, .task, .row, .page, .button, .printer-menu, .print-panel, .print-panel-body, .setting-row, .more-settings, .print-stage, .run, .guide-step, .guide-text, .guide-actions')];
    return wide.filter((element) => element.scrollWidth > element.clientWidth + 1).map((element) => element.className || element.tagName);
  });
  expect(cut).toEqual([]);
}

/** Measured once the colours have settled: halfway through a transition, none is the right one. */
export async function expectAccessible(page: Page): Promise<void> {
  await page.evaluate(() =>
    Promise.allSettled(document.getAnimations().filter((animation) => animation.effect?.getComputedTiming().iterations !== Infinity).map((animation) => animation.finished)),
  );
  expect((await new AxeBuilder({ page }).analyze()).violations).toEqual([]);
}
