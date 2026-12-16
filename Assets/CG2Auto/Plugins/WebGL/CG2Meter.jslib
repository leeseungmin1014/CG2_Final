mergeInto(LibraryManager.library, {
  // 페이지 주소 입력(내비게이션 시작) 뒤 흐른 ms — 첫 화면까지 걸린 시간
  CG2Now: function () { return performance.now(); },
  // 측정 결과 JSON → window.cg2Result (브라우저 콘솔에서 읽는다)
  CG2Report: function (ptr) { window.cg2Result = UTF8ToString(ptr); console.log("[CG2METER] " + window.cg2Result); }
});
