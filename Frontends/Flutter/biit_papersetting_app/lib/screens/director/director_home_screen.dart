import 'package:material_ui/material_ui.dart';

import '../../services/auth_service.dart';
import '../auth/signed_in_screen.dart';

// Home page of the Director role. Its real content is built in a later step.
class DirectorHomeScreen extends StatelessWidget {
  const DirectorHomeScreen({super.key, required this.auth});

  final AuthService auth;

  @override
  Widget build(BuildContext context) {
    return SignedInScreen(auth: auth, title: 'Director');
  }
}
