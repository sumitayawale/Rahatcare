// CR-044: loaded as a file (not an inline script) so the Content-Security-Policy can forbid inline scripts.
// CR-034: apply the saved text size / high contrast before the first paint (display preferences only).
// With no saved choice, the last role's default is used (elders start at A+); see src/prefs.jsx.
try { var p = JSON.parse(localStorage.getItem('rahatcare.displayPrefs') || '{}');
  var t = [0, 1, 2, 3, 4].indexOf(p.textSize) >= 0 ? p.textSize : ([1, 2].indexOf(p.roleDefault) >= 0 ? p.roleDefault : 1);
  document.documentElement.dataset.textSize = String(t);
  if (p.highContrast === true) document.documentElement.classList.add('hc'); } catch (e) {}
