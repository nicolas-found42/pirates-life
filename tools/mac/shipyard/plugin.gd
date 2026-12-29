@tool
extends EditorPlugin

class GameFiles extends EditorExportPlugin:
    func _get_name() -> String:
        return "GameFiles"

    func _export_begin(_features, _debug, _path, _flags):
        for dir in ["res://ui", "res://art", "res://audio"]:
            include_tree(dir)

    func include_tree(dir: String):
        for name in DirAccess.get_files_at(dir):
            if name.begins_with(".") or name.ends_with(".import"):
                continue
            var path = dir.path_join(name)
            add_file(path, FileAccess.get_file_as_bytes(path), false)
        for name in DirAccess.get_directories_at(dir):
            include_tree(dir.path_join(name))

var packer := GameFiles.new()

func _enter_tree():
    add_export_plugin(packer)

func _exit_tree():
    remove_export_plugin(packer)
