import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';

// Returns up to two initials, for example "Dr. Saeed Iqbal" gives "SI".
String initialsOf(String name) {
  const List<String> titles = ['dr', 'mr', 'ms', 'mrs', 'prof'];
  String result = '';
  for (final String word in name.split(' ')) {
    final String clean = word.replaceAll('.', '').trim();
    final bool isTitle = titles.contains(clean.toLowerCase());
    if (clean.isNotEmpty && !isTitle && result.length < 2) {
      result = result + clean.substring(0, 1).toUpperCase();
    }
  }
  return result;
}

// A round photo. Shows the person's initials when there is no photo.
//
// Used in: home headers, profiles, comments, courses and handover.
class AppAvatar extends StatelessWidget {
  const AppAvatar({
    super.key,
    required this.name,
    this.photo,
    this.size = AppSizes.avatar,
    this.fill = AppColors.successFill,
    this.textColor = AppColors.primary,
  });

  final String name;
  final ImageProvider? photo;
  final double size;
  final Color fill;
  final Color textColor;

  @override
  Widget build(BuildContext context) {
    Widget? letters;
    if (photo == null) {
      letters = Text(
        initialsOf(name),
        style: AppTextStyles.label.copyWith(
          color: textColor,
          fontSize: size / 3,
        ),
      );
    }
    return CircleAvatar(
      radius: size / 2,
      backgroundColor: fill,
      backgroundImage: photo,
      child: letters,
    );
  }
}
