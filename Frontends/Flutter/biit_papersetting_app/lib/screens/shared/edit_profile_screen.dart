import 'dart:typed_data';

import 'package:file_picker/file_picker.dart';
import 'package:material_ui/material_ui.dart';

import '../../models/user_profile.dart';
import '../../services/api_exception.dart';
import '../../services/profile_service.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../../widgets/shared/confirm_dialog.dart';
import '../../widgets/shared/edit_profile_form.dart';
import '../../widgets/shared/headers.dart';

// Edit own profile. Name and phone are saved with "Save Changes"; a photo is
// added or removed immediately.
class EditProfileScreen extends StatefulWidget {
  const EditProfileScreen({
    super.key,
    required this.service,
    required this.profile,
    this.photoBytes,
  });

  final ProfileService service;
  final UserProfile profile;
  final Uint8List? photoBytes;

  @override
  State<EditProfileScreen> createState() {
    return _EditProfileScreenState();
  }
}

class _EditProfileScreenState extends State<EditProfileScreen> {
  final GlobalKey<FormState> _formKey = GlobalKey<FormState>();
  final TextEditingController _name = TextEditingController();
  final TextEditingController _email = TextEditingController();
  final TextEditingController _phone = TextEditingController();
  final TextEditingController _department = TextEditingController();
  final TextEditingController _designation = TextEditingController();

  Uint8List? _photoBytes;
  bool _photoBusy = false;
  bool _saving = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    final UserProfile profile = widget.profile;
    _name.text = profile.fullName;
    _email.text = profile.email;
    _phone.text = profile.phoneNumber ?? '';
    _department.text = profile.departmentCode ?? '';
    _designation.text = profile.designation ?? '';
    _photoBytes = widget.photoBytes;
  }

  @override
  void dispose() {
    _name.dispose();
    _email.dispose();
    _phone.dispose();
    _department.dispose();
    _designation.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    final FormState? form = _formKey.currentState;
    if (_saving || form == null || !form.validate()) {
      return;
    }
    setState(() {
      _saving = true;
      _error = null;
    });
    try {
      await widget.service.save(_name.text.trim(), _phone.text.trim());
      if (!mounted) {
        return;
      }
      showAppSnackBar(context, 'Profile saved.');
      Navigator.pop(context);
    } on ApiException catch (error) {
      if (!mounted) {
        return;
      }
      setState(() {
        _saving = false;
        _error = error.message;
      });
    }
  }

  Future<void> _photoPressed() async {
    if (_photoBytes == null) {
      await _addPhoto();
    } else {
      await _removePhoto();
    }
  }

  Future<void> _addPhoto() async {
    final PlatformFile? file = await FilePicker.pickFile(
      type: FileType.custom,
      allowedExtensions: ['png', 'jpg', 'jpeg', 'webp'],
    );
    if (file == null || !mounted) {
      return;
    }
    final Uint8List bytes = await file.readAsBytes();
    if (!mounted) {
      return;
    }
    if (bytes.length > ProfileService.maxPhotoBytes) {
      setState(() {
        _error = 'The profile photo must be 2 MB or smaller.';
      });
      return;
    }
    setState(() {
      _photoBusy = true;
      _error = null;
    });
    try {
      await widget.service.uploadPhoto(file.name, bytes);
      if (!mounted) {
        return;
      }
      setState(() {
        _photoBytes = bytes;
        _photoBusy = false;
      });
      showAppSnackBar(context, 'Photo updated.');
    } on ApiException catch (error) {
      if (!mounted) {
        return;
      }
      setState(() {
        _photoBusy = false;
        _error = error.message;
      });
    }
  }

  Future<void> _removePhoto() async {
    final bool removed = await showConfirmDialog(
      context,
      ConfirmDialog(
        title: 'Remove photo?',
        message: 'Your initials will be shown instead.',
        confirmLabel: 'Remove',
        destructive: true,
        onConfirm: (String comment) async {
          try {
            await widget.service.removePhoto();
          } on ApiException catch (error) {
            return error.message;
          }
          return null;
        },
      ),
    );
    if (removed && mounted) {
      setState(() {
        _photoBytes = null;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    ImageProvider? photo;
    final Uint8List? bytes = _photoBytes;
    if (bytes != null) {
      photo = MemoryImage(bytes);
    }
    return Scaffold(
      body: SafeArea(
        child: Column(
          children: [
            ScreenHeader(
              title: 'Edit Profile',
              onBack: () {
                Navigator.pop(context);
              },
            ),
            Expanded(
              child: EditProfileForm(
                formKey: _formKey,
                name: widget.profile.fullName,
                photo: photo,
                nameController: _name,
                emailController: _email,
                phoneController: _phone,
                departmentController: _department,
                designationController: _designation,
                photoBusy: _photoBusy,
                saving: _saving,
                errorMessage: _error,
                onPhotoPressed: _photoPressed,
                onSave: _save,
                onCancel: () {
                  Navigator.pop(context);
                },
              ),
            ),
          ],
        ),
      ),
    );
  }
}
