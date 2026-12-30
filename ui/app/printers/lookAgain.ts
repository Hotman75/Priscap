/** Some printers take a moment to notice what was done, and the first answer can be a look that had begun before. */
const secondLookDelay = 2500;

/** Asks the printer how it is, and once more a little later if it still complains. Nothing is sent to change anything. */
export async function lookAgain(look: () => Promise<unknown>, stillComplains: () => boolean): Promise<void> {
  await look();
  await new Promise((resolve) => setTimeout(resolve, secondLookDelay));
  if (stillComplains()) await look();
}
