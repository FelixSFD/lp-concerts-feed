import {UserDto} from '../../modules/lpshows-api/v3';

export class User {
  static fromClaims(claims: any): UserDto {
    let user: UserDto = {
      id: claims['sub'],
      createdAt: undefined,
      originCountryCode: undefined,
      updatedAt: undefined,
      username: claims['custom:display_name']
    };

    return user;
  }
}
