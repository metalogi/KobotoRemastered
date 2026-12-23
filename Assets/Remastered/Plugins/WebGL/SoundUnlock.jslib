// Browsers keep sound off until the page has been tapped, clicked or a key pressed. Unity asks for it
// when a press starts, which phones do not count, and then only tries again every 0.4 s. A sound played
// in between starts late and part of the way in, as if it had been playing since then.
// Returns 1 once sound is on; from the first call, the end of a press turns it on straight away.
mergeInto(LibraryManager.library, {
  KobotoSoundUnlocked__deps: ['$WEBAudio'],
  KobotoSoundUnlocked: function () {
    if (!WEBAudio.audioContext) return 1; // no sound at all: nothing to wait for
    if (!WEBAudio.kobotoUnlock && !WEBAudio.contextIsRunning) {
      var events = ['touchend', 'mouseup', 'keydown'];
      WEBAudio.kobotoUnlock = function () {
        WEBAudio.audioContext.resume().then(function () {
          events.forEach(function (name) { window.removeEventListener(name, WEBAudio.kobotoUnlock, true); });
        }).catch(function () {});
      };
      events.forEach(function (name) { window.addEventListener(name, WEBAudio.kobotoUnlock, true); });
    }
    return WEBAudio.contextIsRunning ? 1 : 0;
  }
});
