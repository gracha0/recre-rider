mergeInto(LibraryManager.library, {
  // marges de l'encoche et de la barre du bas (haut, droite, bas, gauche), puis pixels du jeu par point d'écran
  RecreEcran: function (p) {
    var z = document.getElementById('zones'), c = Module['canvas'], s = z ? getComputedStyle(z) : null, k = c && c.clientWidth ? c.width / c.clientWidth : 1;
    var v = s ? [parseFloat(s.paddingTop), parseFloat(s.paddingRight), parseFloat(s.paddingBottom), parseFloat(s.paddingLeft)] : [0, 0, 0, 0];
    for (var i = 0; i < 4; i++) HEAPF32[(p >> 2) + i] = (v[i] || 0) * k; HEAPF32[(p >> 2) + 4] = k;
  }
});
