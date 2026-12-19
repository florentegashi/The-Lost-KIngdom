mergeInto(LibraryManager.library, {
  // Whether the browser really holds the mouse for the game. Pressing Escape releases it without telling the game.
  LostKingdomMouseHeld: function () { return document.pointerLockElement ? 1 : 0; }
});
