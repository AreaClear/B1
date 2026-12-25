const FACTOR = __FACTOR__;
function log(m) { send({ t: m }); }
try {
  const lib = "libil2cpp.so";
  const ex = n => Module.findExportByName(lib, n);
  for (const n of ["il2cpp_domain_get","il2cpp_domain_get_assemblies","il2cpp_assembly_get_image","il2cpp_class_from_name","il2cpp_class_get_method_from_name"])
    if (!ex(n)) log("missing " + n);
  const domainGet = new NativeFunction(ex("il2cpp_domain_get"), "pointer", []);
  const getAsms = new NativeFunction(ex("il2cpp_domain_get_assemblies"), "pointer", ["pointer","pointer"]);
  const getImage = new NativeFunction(ex("il2cpp_assembly_get_image"), "pointer", ["pointer"]);
  const classFromName = new NativeFunction(ex("il2cpp_class_from_name"), "pointer", ["pointer","pointer","pointer"]);
  const methodFromName = new NativeFunction(ex("il2cpp_class_get_method_from_name"), "pointer", ["pointer","pointer","int"]);
  const u8 = s => Memory.allocUtf8String(s);
  const domain = domainGet();
  const countPtr = Memory.alloc(Process.pointerSize);
  const asms = getAsms(domain, countPtr);
  const count = countPtr.readUInt();
  let klass = null;
  for (let i = 0; i < count; i++) {
    const asm = asms.add(i * Process.pointerSize).readPointer();
    if (asm.isNull()) continue;
    const img = getImage(asm);
    if (!img || img.isNull()) continue;
    const k = classFromName(img, u8("UnityEngine"), u8("Time"));
    if (k && !k.isNull()) { klass = k; break; }
  }
  if (!klass) { log("Time class not found"); }
  else {
    let hooked = 0;
    for (const name of ["get_smoothDeltaTime","get_unscaledDeltaTime"]) {
      const m = methodFromName(klass, u8(name), 0);
      if (!m || m.isNull()) continue;
      const fn = m.readPointer();
      if (fn.isNull()) continue;
      Interceptor.attach(fn, { onLeave() { try {
        if (Process.arch === "x64") { const v = this.context.xmm0.readFloat(); if (v > 0) this.context.xmm0.writeFloat(v / FACTOR); }
        else if (Process.arch === "arm64") { const v = this.context.s0.readFloat(); if (v > 0) this.context.s0.writeFloat(v / FACTOR); }
      } catch (e) {} } });
      hooked++; log("hooked " + name);
    }
    if (hooked === 0) log("no deltaTime getter found");
  }
} catch (e) { log("error: " + e); }
