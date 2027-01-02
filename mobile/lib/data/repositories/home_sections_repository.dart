import '../api/api_client.dart';
import '../dto/catalog_dto.dart';

/// The Home sections an administrator can restyle.
enum HomeSectionKey { specialOffer, buyAgain, todaysDeals, onlyForYou }

/// How one Home section looks: set in the portal, the same for every customer.
class HomeSectionConfig {
  const HomeSectionConfig({required this.key, this.background, this.boxSize = 'medium', this.rows = 1, this.offerId, this.offerTitle});
  final HomeSectionKey key;

  /// `#RRGGBB`, or null for the page colour.
  final String? background;

  /// small, medium or large.
  final String boxSize;

  /// 1 to 3 rows of product boxes.
  final int rows;
  final String? offerId, offerTitle;

  double get boxWidth => switch (boxSize) { 'small' => 120.0, 'large' => 170.0, _ => 140.0 };

  /// What a store with nothing saved shows, in the order it always has.
  static const defaults = [HomeSectionConfig(key: HomeSectionKey.buyAgain), HomeSectionConfig(key: HomeSectionKey.todaysDeals)];

  static HomeSectionConfig? fromJson(Map<String, dynamic> j) {
    final key = switch (j['key']) {
      'SpecialOffer' => HomeSectionKey.specialOffer,
      'BuyAgain' => HomeSectionKey.buyAgain,
      'TodaysDeals' => HomeSectionKey.todaysDeals,
      'OnlyForYou' => HomeSectionKey.onlyForYou,
      _ => null,
    };
    if (key == null) return null;
    return HomeSectionConfig(
      key: key,
      background: j['background'] as String?,
      boxSize: (j['boxSize'] as String?) ?? 'medium',
      rows: ((j['rows'] as num?)?.toInt() ?? 1).clamp(1, 3),
      offerId: j['campaignId'] as String?,
      offerTitle: j['campaignTitle'] as String?,
    );
  }
}

abstract class HomeSectionsRepository {
  /// The visible sections of Home, in order: the same for every customer in every store.
  Future<List<HomeSectionConfig>> sections();
}

class ApiHomeSectionsRepository implements HomeSectionsRepository {
  ApiHomeSectionsRepository(this._api);
  final ApiClient _api;

  @override
  Future<List<HomeSectionConfig>> sections() => _api.get(
    '/api/catalog/home-sections',
    parse: (d) => [for (final j in (d as List? ?? const [])) ?HomeSectionConfig.fromJson(asObject(j))],
  );
}

class LocalHomeSectionsRepository implements HomeSectionsRepository {
  @override
  Future<List<HomeSectionConfig>> sections() async => HomeSectionConfig.defaults;
}
