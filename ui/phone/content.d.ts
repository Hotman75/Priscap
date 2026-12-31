/** Written by phoneContent.ts when the page is built. */
declare module 'virtual:phone-content' {
  export const texts: Readonly<Record<string, Readonly<Record<string, string>>>>;
  export const icons: Readonly<Record<string, readonly (readonly [string, Readonly<Record<string, string>>])[]>>;
}
