// Carta de presentación a medida (Personal OS). Lee datos.json: nombre, contacto, empresa, fecha, idioma y carta (párrafos).
#let d = json("datos.json")
#let acento = rgb("#1f4e79")
#set document(title: d.at("titulo", default: "Carta"), author: d.at("nombre", default: ""))
#set page(paper: "a4", margin: (x: 2.2cm, y: 2cm))
#set text(font: ("Inter", "Noto Sans", "Liberation Sans", "DejaVu Sans"), size: 10.5pt, lang: d.at("idioma", default: "es"))
#set par(justify: true, leading: 0.7em, spacing: 1.1em)

#text(size: 15pt, weight: "bold", d.at("nombre", default: ""))
#linebreak()
#text(size: 9pt, fill: luma(80), {
  let c = d.at("contacto", default: (:))
  (c.at("email", default: ""), c.at("telefono", default: ""), c.at("ciudad", default: "")).filter(p => p != "").join("  ·  ")
})
#v(0.3em)
#line(length: 100%, stroke: 0.6pt + acento)
#v(0.8em)

#align(right, d.at("fecha", default: ""))
#if d.at("empresa", default: "") != "" [*#d.at("empresa")*]
#v(0.6em)

#for p in d.at("parrafos", default: ()) [#p #parbreak()]
