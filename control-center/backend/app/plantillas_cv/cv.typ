// CV a medida (Personal OS). Lee datos.json (lo escribe modules/a_medida.py): mismo esquema que el CV maestro.
// Una página, sobria, en la fuente sin serifa del sistema. Sin enlaces activos ni nada que se ejecute.
#let d = json("datos.json")
#let t = d.at("textos")
#let acento = rgb("#1f4e79")
#set document(title: d.at("nombre", default: "CV"), author: d.at("nombre", default: ""))
#set page(paper: "a4", margin: (x: 1.6cm, y: 1.4cm))
#set text(font: ("Inter", "Noto Sans", "Liberation Sans", "DejaVu Sans"), size: 9.6pt, lang: d.at("idioma", default: "es"))
#set par(justify: false, leading: 0.55em)

#let seccion(titulo) = {
  v(0.55em)
  text(size: 10.5pt, weight: "bold", fill: acento, upper(titulo))
  v(-0.45em)
  line(length: 100%, stroke: 0.6pt + acento)
  v(0.15em)
}
#let fechas(x) = {
  let i = x.at("inicio", default: "")
  let f = x.at("fin", default: "")
  if i != "" or f != "" { [#i – #if f == "" { t.at("actual") } else { f }] }
}

#align(left)[
  #text(size: 19pt, weight: "bold", d.at("nombre", default: ""))
  #if d.at("titular", default: "") != "" { linebreak(); text(size: 11pt, fill: acento, d.at("titular")) }
  #linebreak()
  #text(size: 8.8pt, fill: luma(80), {
    let c = d.at("contacto", default: (:))
    let partes = (c.at("email", default: ""), c.at("telefono", default: ""), c.at("ciudad", default: ""))
    partes += c.at("enlaces", default: ()).map(e => e.at("url", default: ""))
    partes.filter(p => p != "").join("  ·  ")
  })
]

#if d.at("resumen", default: "") != "" {
  seccion(t.at("resumen"))
  d.at("resumen")
}

#if d.at("experiencia", default: ()).len() > 0 {
  seccion(t.at("experiencia"))
  for x in d.at("experiencia") {
    block(breakable: false, below: 0.7em)[
      #grid(columns: (1fr, auto), [*#x.at("puesto", default: "")* · #x.at("empresa", default: "")#if x.at("lugar", default: "") != "" [, #x.at("lugar")]],
        text(fill: luma(80), fechas(x)))
      #for l in x.at("logros", default: ()) [- #l]
    ]
    v(0.3em)
  }
}

#if d.at("proyectos", default: ()).len() > 0 {
  seccion(t.at("proyectos"))
  for x in d.at("proyectos") [- *#x.at("nombre", default: "")*: #x.at("descripcion", default: "")]
}

#if d.at("formacion", default: ()).len() > 0 {
  seccion(t.at("formacion"))
  for x in d.at("formacion") {
    grid(columns: (1fr, auto), [*#x.at("titulo", default: "")* · #x.at("centro", default: "")#if x.at("detalle", default: "") != "" [ — #x.at("detalle")]],
      text(fill: luma(80), fechas(x)))
    v(0.2em)
  }
}

#{
  let h = d.at("habilidades", default: ())
  let i = d.at("idiomas", default: ())
  let c = d.at("certificaciones", default: ())
  if h.len() + i.len() + c.len() > 0 {
    seccion(t.at("habilidades"))
    if h.len() > 0 [*#t.at("competencias"):* #h.join(", ") \ ]
    if i.len() > 0 [*#t.at("idiomas"):* #i.map(x => x.at("idioma", default: "") + " (" + x.at("nivel", default: "") + ")").join(", ") \ ]
    if c.len() > 0 [*#t.at("certificaciones"):* #c.join(", ")]
  }
}
