/** Full-page navigation (leaving the SPA for Identity or Web.Bff). One place, so tests can replace it. */
export const browserNavigation = {
  assign(url: string) {
    window.location.assign(url);
  },
};
