import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import 'app_banner.dart';
import 'app_button.dart';
import 'app_text_field.dart';
import 'profile_widgets.dart';

// The edit profile page: photo, five fields, "Save Changes" and "Cancel".
// Only name, phone and photo can be changed. Email, department and
// designation are shown locked.
//
// Used in: edit profile of every role.
class EditProfileForm extends StatelessWidget {
  const EditProfileForm({
    super.key,
    required this.formKey,
    required this.name,
    required this.nameController,
    required this.emailController,
    required this.phoneController,
    required this.departmentController,
    required this.designationController,
    required this.onPhotoPressed,
    required this.onSave,
    required this.onCancel,
    this.photo,
    this.photoBusy = false,
    this.saving = false,
    this.errorMessage,
  });

  final GlobalKey<FormState> formKey;
  // Used for the initials when there is no photo.
  final String name;
  final TextEditingController nameController;
  final TextEditingController emailController;
  final TextEditingController phoneController;
  final TextEditingController departmentController;
  final TextEditingController designationController;
  // Adds a photo, or removes the current one.
  final VoidCallback onPhotoPressed;
  final VoidCallback onSave;
  final VoidCallback onCancel;
  final ImageProvider? photo;
  final bool photoBusy;
  final bool saving;
  final String? errorMessage;

  @override
  Widget build(BuildContext context) {
    VoidCallback? cancel = onCancel;
    if (saving) {
      cancel = null;
    }

    final List<Widget> fields = [
      EditablePhoto(
        name: name,
        photo: photo,
        canRemove: photo != null,
        busy: photoBusy,
        onPressed: onPhotoPressed,
      ),
      const SizedBox(height: AppSpacing.lg),
      AppTextField(
        label: 'Full Name',
        controller: nameController,
        fieldStyle: AppFieldStyle.large,
        prefixIcon: Icons.person_outline,
        enabled: !saving,
        validator: _checkName,
      ),
      const SizedBox(height: AppSpacing.lg),
      AppTextField(
        label: 'Email',
        controller: emailController,
        fieldStyle: AppFieldStyle.large,
        prefixIcon: Icons.mail_outline,
        enabled: false,
      ),
      const SizedBox(height: AppSpacing.lg),
      AppTextField(
        label: 'Phone',
        hint: 'Enter your phone number',
        controller: phoneController,
        fieldStyle: AppFieldStyle.large,
        prefixIcon: Icons.phone_outlined,
        keyboardType: TextInputType.phone,
        enabled: !saving,
        validator: _checkPhone,
      ),
      const SizedBox(height: AppSpacing.lg),
      AppTextField(
        label: 'Department',
        hint: 'Not set',
        controller: departmentController,
        fieldStyle: AppFieldStyle.large,
        prefixIcon: Icons.apartment_outlined,
        enabled: false,
      ),
      const SizedBox(height: AppSpacing.lg),
      AppTextField(
        label: 'Designation',
        hint: 'Not set',
        controller: designationController,
        fieldStyle: AppFieldStyle.large,
        prefixIcon: Icons.workspace_premium_outlined,
        enabled: false,
      ),
      const SizedBox(height: AppSpacing.md),
      const Text(
        'Email, department and designation cannot be changed here.',
        style: AppTextStyles.caption,
      ),
    ];

    final String? problem = errorMessage;
    if (problem != null) {
      fields.add(const SizedBox(height: AppSpacing.md));
      fields.add(AppBanner(message: problem, tone: BannerTone.error));
    }

    fields.add(const SizedBox(height: AppSpacing.xxl));
    fields.add(
      AppButton(
        label: 'Save Changes',
        size: AppButtonSize.login,
        expand: true,
        busy: saving,
        onPressed: onSave,
      ),
    );
    fields.add(const SizedBox(height: AppSpacing.md));
    fields.add(
      Center(
        child: TextLinkButton(label: 'Cancel', onPressed: cancel),
      ),
    );

    return Form(
      key: formKey,
      // A Column keeps every field built, so all of them are validated.
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(AppSpacing.screen),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: fields,
        ),
      ),
    );
  }

  String? _checkName(String? value) {
    final String text = (value ?? '').trim();
    if (text.isEmpty) {
      return 'Enter your full name.';
    }
    if (text.length > 200) {
      return 'Use at most 200 characters.';
    }
    return null;
  }

  String? _checkPhone(String? value) {
    final String text = (value ?? '').trim();
    if (text.length > 30) {
      return 'Use at most 30 characters.';
    }
    return null;
  }
}
