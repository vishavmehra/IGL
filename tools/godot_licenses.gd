# Writes the engine's own licence texts to the file named after "--". Used by export.ps1.
extends SceneTree

func _init():
	var out := FileAccess.open(OS.get_cmdline_user_args()[0], FileAccess.WRITE)
	out.store_line(Engine.get_license_text())
	out.store_line("\nComponents built into the engine\n")
	for part in Engine.get_copyright_info():
		out.store_line(part["name"])
		for piece in part["parts"]:
			for holder in piece["copyright"]:
				out.store_line("  (c) " + holder)
			out.store_line("  licence: " + piece["license"])
	var texts := Engine.get_license_info()
	for id in texts:
		out.store_line("\n---- " + id + " ----\n")
		out.store_line(texts[id])
	out.close()
	quit()
