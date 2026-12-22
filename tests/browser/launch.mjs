export function launch(engine, connectOptions) {
  return connectOptions ? engine.connect(connectOptions) : engine.launch()
}
